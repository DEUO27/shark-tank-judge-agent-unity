"""Levanta los 4 agentes en esta computadora y los conecta por ngrok. Unity lo lanza solo al darle Play.

    python correr_local.py [--padre PID] [--sin-ngrok]

Usa el código de los mismos notebooks:
  - 1, 2 y 3 (jueces) en los puertos 8001, 8002 y 8003, cada uno en su propio proceso.
  - 4 (emprendedor + Servicio para Unity) en el puerto 8000.

ngrok: el plan gratis da un solo dominio por cuenta, así que se abre UN túnel hacia una "puerta"
(puerto 8080) que reparte por ruta:
    https://<dominio>/financiero  -> juez financiero
    https://<dominio>/tecnologico -> juez tecnológico
    https://<dominio>/mercado     -> juez de mercado
    https://<dominio>/servicio    -> Servicio para Unity
El emprendedor llama a los jueces por esas URLs públicas. Si ngrok falla (sin token, o la cuenta
ya tiene el dominio abierto en otro lado), se usan las direcciones locales y queda anotado.

Claves en Agentes/.env (o variables de entorno): AZURE_API_KEY y NGROK_AUTH_TOKEN.
Con --padre, todo se cierra solo cuando se cierra ese proceso (Unity).
Los mensajes de cada agente quedan en Agentes/logs/ y la conexión en logs/conexion.json.
"""
import http.server, json, os, shutil, subprocess, sys, threading, time, types, urllib.error, urllib.request

AQUI = os.path.dirname(os.path.abspath(__file__))
LOGS = os.path.join(AQUI, "logs")
PUERTO_SERVICIO = 8000
PUERTO_PUERTA = 8080
JUECES = [  # clave, notebook, puerto, ruta pública
    ("financial", "1_juez_financiero.ipynb", 8001, "financiero"),
    ("technical", "2_juez_tecnologico.ipynb", 8002, "tecnologico"),
    ("market", "3_juez_mercado.ipynb", 8003, "mercado"),
]
EMPRENDEDOR = "4_emprendedor_servicio_unity.ipynb"
RUTAS = {ruta: puerto for _, _, puerto, ruta in JUECES}
RUTAS["servicio"] = PUERTO_SERVICIO
AVISO_NGROK = {"ngrok-skip-browser-warning": "true"}

# Celdas que solo sirven en Colab: instalar paquetes, probar la conexión, abrir ngrok o imprimir el historial.
SALTAR = ("!pip", "%%writefile", "test_crew", "check_public_url()", "check_judge()",
          "ngrok.connect(PORT)", "check_conversation()")

al_salir = []   # se corre antes de cerrar (por ejemplo, cerrar ngrok)


def leer_env():
    ruta = os.path.join(AQUI, ".env")
    if os.path.exists(ruta):
        for linea in open(ruta, encoding="utf-8"):
            linea = linea.strip()
            if linea and not linea.startswith("#") and "=" in linea:
                k, v = linea.split("=", 1)
                os.environ.setdefault(k.strip(), v.strip().strip('"'))


def preparar():
    os.environ.setdefault("CREWAI_TRACING_ENABLED", "false")
    os.environ.setdefault("CREWAI_DISABLE_TELEMETRY", "true")
    os.environ.setdefault("OTEL_SDK_DISABLED", "true")
    os.environ.setdefault("NGROK_AUTH_TOKEN", "no-se-usa-en-los-notebooks")
    # Los notebooks importan langchain_openai (no lo usan) y pyngrok. El túnel lo abre este script,
    # así que dentro de los notebooks ngrok no hace nada.
    lc = types.ModuleType("langchain_openai")
    lc.AzureChatOpenAI = lc.ChatOpenAI = object
    sys.modules["langchain_openai"] = lc
    pn = types.ModuleType("pyngrok")

    class _Ngrok:
        def set_auth_token(self, *a, **k):
            pass

        def connect(self, *a, **k):
            raise RuntimeError("el túnel lo abre correr_local.py")

    pn.ngrok = _Ngrok()
    sys.modules["pyngrok"] = pn


def reintentar_llamadas():
    """Si una llamada HTTP se corta antes de tener respuesta (por ejemplo, el túnel de ngrok tras mucho
    tiempo sin uso), se reintenta hasta 3 veces en lugar de tumbar toda la sesión."""
    import requests
    original = requests.sessions.Session.request

    def con_reintentos(self, method, url, **kwargs):
        for intento in range(3):
            try:
                return original(self, method, url, **kwargs)
            except requests.exceptions.ConnectionError as e:
                if intento == 2:
                    raise
                print(f"reintento {intento + 1} de {method} {url}: {e}", flush=True)
                time.sleep(1.5)

    requests.sessions.Session.request = con_reintentos


def mandar_a_log(nombre):
    os.makedirs(LOGS, exist_ok=True)
    f = open(os.path.join(LOGS, nombre + ".log"), "w", encoding="utf-8", buffering=1)
    sys.stdout = sys.stderr = f


def salir():
    for f in al_salir:
        try:
            f()
        except Exception:
            pass
    os._exit(0)


def vigilar(pid):
    """Cierra este proceso cuando se cierre el proceso pid."""
    def esperar():
        if os.name == "nt":
            import ctypes
            k = ctypes.windll.kernel32
            h = k.OpenProcess(0x00100000, False, pid)  # SYNCHRONIZE
            if h:
                k.WaitForSingleObject(h, 0xFFFFFFFF)
        else:
            while True:
                try:
                    os.kill(pid, 0)
                except OSError:
                    break
                time.sleep(2)
        salir()
    threading.Thread(target=esperar, daemon=True).start()


def correr_notebook(ruta, servicio=False, urls=None):
    nb = json.load(open(ruta, encoding="utf-8"))
    ns = {"__name__": "__notebook__"}
    for celda in nb["cells"]:
        if celda["cell_type"] != "code":
            continue
        src = "".join(celda["source"])
        if any(s in src for s in SALTAR):
            continue
        if servicio:
            src = src.replace("USE_NGROK = True", "USE_NGROK = False")
            src = src.replace("SERVICE_PORT = 8000", f"SERVICE_PORT = {PUERTO_SERVICIO}")
        exec(compile(src, ruta, "exec"), ns)
        if servicio and "JUDGE_URLS = {" in src:
            ns["JUDGE_URLS"] = dict(urls)
            print("URLs de los jueces:", ns["JUDGE_URLS"], flush=True)
    return ns


def responde(url, timeout=3):
    try:
        req = urllib.request.Request(url, headers=AVISO_NGROK)
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.status == 200
    except Exception:
        return False


# ---------- Puerta: un solo puerto que reparte por ruta (para el túnel de ngrok) ----------

class Puerta(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def reenviar(self):
        partes = self.path.lstrip("/").split("/", 1)
        puerto = RUTAS.get(partes[0])
        if puerto is None:
            self.responder(404, b'{"error": "ruta desconocida"}', "application/json")
            return
        destino = f"http://127.0.0.1:{puerto}/" + (partes[1] if len(partes) > 1 else "")
        largo = int(self.headers.get("Content-Length") or 0)
        cuerpo = self.rfile.read(largo) if largo else None
        req = urllib.request.Request(destino, data=cuerpo, method=self.command,
                                     headers={"Content-Type": self.headers.get("Content-Type", "application/json")})
        try:
            with urllib.request.urlopen(req, timeout=600) as r:
                self.responder(r.status, r.read(), r.headers.get("Content-Type", "application/json"))
        except urllib.error.HTTPError as e:
            self.responder(e.code, e.read(), e.headers.get("Content-Type", "application/json"))
        except Exception as e:
            self.responder(502, json.dumps({"error": str(e)}).encode(), "application/json")

    def responder(self, codigo, cuerpo, tipo):
        self.send_response(codigo)
        self.send_header("Content-Type", tipo)
        self.send_header("Content-Length", str(len(cuerpo)))
        self.end_headers()
        self.wfile.write(cuerpo)

    do_GET = do_POST = do_PUT = do_DELETE = reenviar

    def log_message(self, formato, *args):
        print("[puerta]", self.command, self.path, args[1] if len(args) > 1 else "", flush=True)


def abrir_puerta():
    srv = http.server.ThreadingHTTPServer(("127.0.0.1", PUERTO_PUERTA), Puerta)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    print("puerta en el puerto", PUERTO_PUERTA, flush=True)


ARCHIVO_PID = os.path.join(LOGS, "ngrok.pid")


def cerrar_ngrok_viejo():
    """Si una corrida anterior murió sin cerrar su ngrok, el dominio sigue ocupado: se cierra ese proceso."""
    try:
        pid = int(open(ARCHIVO_PID).read().strip())
    except Exception:
        return
    if os.name == "nt":
        salida = subprocess.run(["tasklist", "/FI", f"PID eq {pid}", "/NH"], capture_output=True, text=True).stdout
        if "ngrok" in salida.lower():
            subprocess.run(["taskkill", "/PID", str(pid), "/F"], capture_output=True)
            print("se cerró un ngrok anterior:", pid, flush=True)
    os.remove(ARCHIVO_PID)


def abrir_ngrok():
    """Abre el túnel hacia la puerta. Devuelve la URL pública o None si no se pudo."""
    token = os.environ.get("NGROK_AUTH_TOKEN", "")
    if not token or token.startswith("no-se-usa"):
        return None, "Falta NGROK_AUTH_TOKEN en Agentes/.env"
    cerrar_ngrok_viejo()
    try:
        from pyngrok import conf, ngrok
        cfg = conf.get_default()
        cfg.auth_token = token
        instalado = shutil.which("ngrok")       # usa el ngrok de la computadora si existe
        if instalado:
            cfg.ngrok_path = instalado
        al_salir.append(ngrok.kill)
        url = ngrok.connect(PUERTO_PUERTA, "http").public_url
        # Se anota el PID para cerrarlo la próxima vez si este proceso muere sin limpiar.
        open(ARCHIVO_PID, "w").write(str(ngrok.get_ngrok_process(cfg).proc.pid))
        return url.rstrip("/"), ""
    except Exception as e:
        texto = str(e)
        if "ERR_NGROK_334" in texto or "already online" in texto:
            texto = "El dominio de ngrok de esta cuenta ya está abierto en otro lado (ERR_NGROK_334). Ciérralo o usa otro token."
        elif "ERR_NGROK_108" in texto:
            texto = "La cuenta de ngrok ya tiene el máximo de sesiones abiertas (ERR_NGROK_108)."
        return None, texto[:400]


def guardar_conexion(datos):
    with open(os.path.join(LOGS, "conexion.json"), "w", encoding="utf-8") as f:
        json.dump(datos, f, ensure_ascii=False, indent=1)


# ---------- Modos ----------

def juez(notebook, puerto, padre):
    mandar_a_log("juez_" + notebook.split("_")[2].split(".")[0])
    if padre:
        vigilar(padre)
    leer_env()
    preparar()
    ns = correr_notebook(os.path.join(AQUI, notebook))
    import uvicorn
    print(ns["JUDGE_LABEL"], "en el puerto", puerto, flush=True)
    uvicorn.run(ns["app"], host="127.0.0.1", port=puerto, log_level="warning")


def todos(padre, usar_ngrok):
    mandar_a_log("servicio")
    if padre:
        vigilar(padre)
    leer_env()
    guardar_conexion({"modo": "iniciando"})
    if not os.environ.get("AZURE_API_KEY"):
        print("Falta AZURE_API_KEY: crea Agentes/.env con la línea AZURE_API_KEY=tu_clave", flush=True)
        sys.exit(2)

    # Los 3 jueces, cada uno en su proceso. Se cierran solos si se cierra este.
    for clave, notebook, puerto, _ in JUECES:
        subprocess.Popen([sys.executable, os.path.abspath(__file__), "juez", notebook, str(puerto), str(os.getpid())],
                         cwd=AQUI, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    limite = time.time() + 180
    for clave, notebook, puerto, _ in JUECES:
        while not responde(f"http://127.0.0.1:{puerto}/status"):
            if time.time() > limite:
                print(f"El juez {clave} no arrancó. Revisa logs/juez_*.log", flush=True)
                sys.exit(3)
            time.sleep(1)
        print("juez listo:", clave, flush=True)

    # ngrok: un túnel a la puerta, y los jueces se llaman por sus URLs públicas.
    abrir_puerta()
    publica, error = abrir_ngrok() if usar_ngrok else (None, "ngrok apagado (--sin-ngrok)")
    if publica and not all(responde(f"{publica}/{ruta}/status", timeout=20) for _, _, _, ruta in JUECES):
        error, publica = "El túnel de ngrok abrió pero los jueces no responden por él.", None
    if publica:
        urls = {clave: f"{publica}/{ruta}" for clave, _, _, ruta in JUECES}
        print("ngrok:", publica, flush=True)
    else:
        urls = {clave: f"http://127.0.0.1:{puerto}" for clave, _, puerto, _ in JUECES}
        print("SIN ngrok, se usa la conexión local:", error, flush=True)

    preparar()
    reintentar_llamadas()
    correr_notebook(os.path.join(AQUI, EMPRENDEDOR), servicio=True, urls=urls)
    guardar_conexion({
        "modo": "ngrok" if publica else "local",
        "ngrok": publica or "",
        "servicio_ngrok": f"{publica}/servicio" if publica else "",
        "servicio_local": f"http://localhost:{PUERTO_SERVICIO}",
        "jueces": urls,
        "error": error,
    })
    print("Servicio listo en el puerto", PUERTO_SERVICIO, flush=True)
    while True:
        time.sleep(3600)


if __name__ == "__main__":
    args = sys.argv[1:]
    if args and args[0] == "juez":
        juez(args[1], int(args[2]), int(args[3]) if len(args) > 3 else 0)
    else:
        padre = int(args[args.index("--padre") + 1]) if "--padre" in args else 0
        todos(padre, "--sin-ngrok" not in args)
