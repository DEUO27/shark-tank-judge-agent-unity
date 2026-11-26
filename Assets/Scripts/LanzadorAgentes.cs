using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

// Al darle Play levanta los 4 agentes (Agentes/correr_local.py): los jueces quedan detrás de un túnel
// de ngrok y el emprendedor les habla por ahí. Unity se conecta solo al Servicio.
// La primera vez crea el entorno de Python e instala los paquetes (Agentes/.venv).
// Los agentes siguen corriendo entre un Play y otro, y se cierran solos al cerrar Unity.
public class LanzadorAgentes : MonoBehaviour
{
    [Tooltip("Si está apagado, Unity usa la URL del panel (por ejemplo, el notebook 4 en Colab)")]
    public bool usarAgentesLocales = true;
    public string urlLocal = "http://localhost:8000";
    public float segundosMaximos = 240f;
    [Tooltip("Unity también habla con el Servicio por ngrok. Gasta la cuota gratis (20,000 peticiones al mes) por las consultas de Unity.")]
    public bool unityPorNgrok = false;

    public string estado { get; private set; } = "";
    public bool listo { get; private set; }
    public bool trabajando { get; private set; }
    public Conexion conexion { get; private set; }

    // Lo que escribe correr_local.py en Agentes/logs/conexion.json
    [System.Serializable]
    public class Conexion
    {
        public string modo;            // "ngrok" o "local"
        public string ngrok;
        public string servicio_ngrok;
        public string servicio_local;
        public string error;
    }

    ServicioCliente servicio;
    Process proceso;

    string carpeta => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Agentes"));
    string pythonVenv => Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer
        ? Path.Combine(carpeta, ".venv", "Scripts", "python.exe")
        : Path.Combine(carpeta, ".venv", "bin", "python");

    void Awake()
    {
        servicio = GetComponent<ServicioCliente>();
    }

    void Start()
    {
        if (usarAgentesLocales) iniciar();
    }

    public void iniciar()
    {
        if (!trabajando) StartCoroutine(levantar());
    }

    IEnumerator levantar()
    {
        trabajando = true;
        listo = false;

        // 1. ¿Ya están corriendo (de un Play anterior)?
        bool corriendo = false;
        yield return revisar(ok => corriendo = ok);
        if (!corriendo)
        {
            if (!File.Exists(Path.Combine(carpeta, "correr_local.py")))
            {
                terminar("No encuentro la carpeta Agentes junto a Assets.");
                yield break;
            }
            // 2. La clave de Azure
            if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AZURE_API_KEY")) && !tieneClave())
            {
                terminar("Falta la clave de Azure: crea Agentes/.env con la línea AZURE_API_KEY=tu_clave");
                yield break;
            }
            // 3. Python y paquetes (solo la primera vez)
            if (!File.Exists(pythonVenv))
            {
                bool instalado = false;
                yield return instalar(ok => instalado = ok);
                if (!instalado) yield break;
            }
            // 4. Los agentes
            estado = "Iniciando los agentes...";
            proceso = correr(pythonVenv, "-u correr_local.py --padre " + Process.GetCurrentProcess().Id);
            if (proceso == null)
            {
                terminar("No se pudo abrir Python.");
                yield break;
            }
            float limite = Time.realtimeSinceStartup + segundosMaximos;
            while (!corriendo)
            {
                if (proceso.HasExited)
                {
                    terminar("Los agentes se cerraron. Revisa Agentes/logs/servicio.log");
                    yield break;
                }
                if (Time.realtimeSinceStartup > limite)
                {
                    terminar("Los agentes tardaron demasiado. Revisa Agentes/logs/");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(2f);
                yield return revisar(ok => corriendo = ok);
            }
        }

        // Esperar a que correr_local.py anote cómo quedó la conexión (ngrok o local).
        float limiteConexion = Time.realtimeSinceStartup + 30f;
        conexion = leerConexion();
        while ((conexion == null || conexion.modo == "iniciando") && Time.realtimeSinceStartup < limiteConexion)
        {
            yield return new WaitForSecondsRealtime(1f);
            conexion = leerConexion();
        }
        bool hayNgrok = conexion != null && conexion.modo == "ngrok";
        if (usarAgentesLocales && servicio != null)
        {
            servicio.urlServicio = unityPorNgrok && hayNgrok ? conexion.servicio_ngrok : urlLocal;
            if (unityPorNgrok && hayNgrok) { servicio.intervaloConexion = 10f; servicio.intervaloConsulta = 2f; }
        }
        listo = true;
        terminar(hayNgrok ? "Agentes listos. Los jueces se comunican por ngrok."
                          : "Agentes listos SIN ngrok (conexión local). " + (conexion != null ? conexion.error : ""));
    }

    Conexion leerConexion()
    {
        string ruta = Path.Combine(carpeta, "logs", "conexion.json");
        try { return File.Exists(ruta) ? JsonUtility.FromJson<Conexion>(File.ReadAllText(ruta)) : null; }
        catch { return null; }
    }

    void terminar(string mensaje)
    {
        estado = mensaje;
        trabajando = false;
    }

    IEnumerator revisar(System.Action<bool> resultado)
    {
        using (var req = UnityWebRequest.Get(urlLocal + "/estado"))
        {
            req.timeout = 3;
            yield return req.SendWebRequest();
            resultado(req.result == UnityWebRequest.Result.Success);
        }
    }

    bool tieneClave()
    {
        string ruta = Path.Combine(carpeta, ".env");
        if (!File.Exists(ruta)) return false;
        foreach (string linea in File.ReadAllLines(ruta))
            if (linea.Trim().StartsWith("AZURE_API_KEY=") && linea.Trim().Length > "AZURE_API_KEY=".Length) return true;
        return false;
    }

    IEnumerator instalar(System.Action<bool> resultado)
    {
        estado = "Instalando los agentes (solo la primera vez, tarda unos minutos)...";
        Directory.CreateDirectory(Path.Combine(carpeta, "logs"));
        string log = Path.Combine(carpeta, "logs", "instalacion.log");
        File.WriteAllText(log, "");

        // Crear el entorno con el Python de la computadora: "py -3" en Windows, si no "python3" o "python".
        string[] candidatos = Application.platform == RuntimePlatform.WindowsEditor
            ? new[] { "py|-3 -m venv .venv", "python|-m venv .venv" }
            : new[] { "python3|-m venv .venv", "python|-m venv .venv" };
        foreach (string c in candidatos)
        {
            string[] partes = c.Split('|');
            Process p = correr(partes[0], partes[1], log);
            if (p == null) continue;
            while (!p.HasExited) yield return null;
            if (p.ExitCode == 0 && File.Exists(pythonVenv)) break;
        }
        if (!File.Exists(pythonVenv))
        {
            terminar("No encontré Python. Instala Python 3.13 (python.org) y dale Play otra vez.");
            resultado(false);
            yield break;
        }

        Process pip = correr(pythonVenv, "-m pip install --no-deps --disable-pip-version-check -r requirements.txt", log);
        float inicio = Time.realtimeSinceStartup;
        while (pip != null && !pip.HasExited)
        {
            estado = "Instalando los agentes (solo la primera vez)... " + Mathf.FloorToInt(Time.realtimeSinceStartup - inicio) + " s";
            yield return null;
        }
        if (pip == null || pip.ExitCode != 0)
        {
            // Sin paquetes completos el entorno no sirve: se borra para reintentar en el siguiente Play.
            try { Directory.Delete(Path.Combine(carpeta, ".venv"), true); } catch { }
            terminar("Falló la instalación. Revisa Agentes/logs/instalacion.log");
            resultado(false);
            yield break;
        }
        resultado(true);
    }

    // Abre un proceso sin ventana en la carpeta Agentes. Si hay log, guarda ahí lo que imprime.
    Process correr(string exe, string argumentos, string log = null)
    {
        var info = new ProcessStartInfo(exe, argumentos)
        {
            WorkingDirectory = carpeta,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = log != null,
            RedirectStandardError = log != null,
        };
        try
        {
            var p = new Process { StartInfo = info };
            if (log != null)
            {
                object candado = new object();
                DataReceivedEventHandler escribir = (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (candado) File.AppendAllText(log, e.Data + "\n");
                };
                p.OutputDataReceived += escribir;
                p.ErrorDataReceived += escribir;
            }
            p.Start();
            if (log != null) { p.BeginOutputReadLine(); p.BeginErrorReadLine(); }
            return p;
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("No se pudo correr " + exe + ": " + e.Message);
            return null;
        }
    }

    // En un juego compilado los agentes se cierran con la app. En el Editor siguen vivos
    // para que el siguiente Play no espere, y se cierran solos al cerrar Unity.
    void OnApplicationQuit()
    {
        if (Application.isEditor) return;
        try { if (proceso != null && !proceso.HasExited) proceso.Kill(); } catch { }
    }
}
