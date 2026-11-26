using UnityEngine;

// Cámara cinemática: siempre en movimiento suave y cambia de toma según lo que pasa.
//  - Antes de la sesión: recorre la escena (general, emprendedor, pantalla, jueces) detrás del menú.
//  - Durante la sesión: enfoca a quien habla. El emprendedor queda a la derecha del cuadro
//    (su retrato sale a la izquierda) y los jueces a la izquierda (su retrato sale a la derecha).
//  - Mientras los agentes piensan: la mesa de jueces. Si un juez se va: toma abierta para verlo salir.
//  - Al terminar: la toma general, con el letrero de resultado.
// Las distancias salen del tamaño real de cada cosa, así el encuadre no depende de números a mano.
public class CamaraCinematica : MonoBehaviour
{
    public bool activa = true;
    [Tooltip("Segundos que tarda en llegar a una toma nueva")]
    public float duracionTransicion = 1.8f;
    [Tooltip("Segundos de cada toma antes de la sesión")]
    public float segundosPorTomaLibre = 8f;
    [Tooltip("Parte de la distancia que se acerca poco a poco durante una toma")]
    public float acercamiento = 0.12f;
    [Tooltip("Vaivén lateral de la cámara (unidades)")]
    public float vaiven = 0.3f;
    [Tooltip("Segundos con la toma general antes de acercarse al emprendedor que llora")]
    public float segundosAntesDelLlanto = 2.5f;

    struct Toma
    {
        public string nombre;
        public Vector3 pos, mira;
        public float fov;
    }

    Camera cam;
    RondaManager ronda;
    DialogoNovela dialogo;
    Emprendedor emprendedor;
    Pantalla pantalla;
    Vector3 posGeneral, miraGeneral, velocidad;
    float fovGeneral;
    Toma actual;
    float inicioToma;
    Vector3 desdePos, desdeMira, miraCamara;
    float desdeFov, progreso = 1f;

    void Start()
    {
        cam = Camera.main;
        ronda = GetComponent<RondaManager>();
        dialogo = GetComponent<DialogoNovela>();
        emprendedor = FindFirstObjectByType<Emprendedor>();
        pantalla = FindFirstObjectByType<Pantalla>();
        if (cam == null) { enabled = false; return; }
        posGeneral = cam.transform.position;
        miraGeneral = posGeneral + cam.transform.forward * 12f;
        fovGeneral = cam.fieldOfView;
        actual = general();
        miraCamara = miraGeneral;
    }

    void LateUpdate()
    {
        Toma deseada = activa ? elegir() : general();
        if (deseada.nombre != actual.nombre)
        {
            // Empieza una transición desde donde está la cámara ahora.
            inicioToma = Time.time;
            desdePos = cam.transform.position;
            desdeMira = miraCamara;
            desdeFov = cam.fieldOfView;
            progreso = 0f;
        }
        actual = deseada;

        // Movimiento continuo dentro de la toma: se acerca despacio y se mece un poco.
        float t = Time.time - inicioToma;
        Vector3 hacia = actual.mira - actual.pos;
        Vector3 derecha = Vector3.Cross(Vector3.up, hacia.normalized).normalized;
        Vector3 objetivo = actual.pos
                         + hacia * Mathf.Min(t * 0.012f, acercamiento)
                         + derecha * Mathf.Sin(Time.time * 0.23f) * vaiven
                         + Vector3.up * Mathf.Sin(Time.time * 0.17f) * vaiven * 0.35f;

        if (progreso < 1f)
        {
            // Transición en arco, tipo grúa: sale hacia el frente del set (lado de la cámara) y sube un poco,
            // así nunca atraviesa la mesa ni a los personajes.
            progreso = Mathf.Min(1f, progreso + Time.deltaTime / duracionTransicion);
            float k = Mathf.SmoothStep(0f, 1f, progreso);
            float arco = Vector3.Distance(desdePos, objetivo) * 0.35f;
            Vector3 control = (desdePos + objetivo) * 0.5f + Vector3.back * arco + Vector3.up * arco * 0.4f;
            Vector3 a1 = Vector3.Lerp(desdePos, control, k), a2 = Vector3.Lerp(control, objetivo, k);
            cam.transform.position = Vector3.Lerp(a1, a2, k);
            miraCamara = Vector3.Lerp(desdeMira, actual.mira, k);
            cam.fieldOfView = Mathf.Lerp(desdeFov, actual.fov, k);
            velocidad = Vector3.zero;
        }
        else
        {
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, objetivo, ref velocidad, 0.6f);
            miraCamara = Vector3.Lerp(miraCamara, actual.mira, 1f - Mathf.Exp(-Time.deltaTime * 4f));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, actual.fov, 1f - Mathf.Exp(-Time.deltaTime * 3f));
        }
        cam.transform.rotation = Quaternion.LookRotation(miraCamara - cam.transform.position);
    }

    Toma elegir()
    {
        if (ronda == null) return general();

        if (ronda.ultimaSesion == null)
        {
            switch ((int)(Time.time / segundosPorTomaLibre) % 4)
            {
                case 0: return general();
                case 1: return tomaEmprendedor(0f, "libre-emprendedor");
                case 2: return tomaPantalla();
                default: return tomaJueces(0f, "libre-jueces");
            }
        }

        if (ronda.terminada)
        {
            // Primero la toma general con el letrero; si perdió, luego se acerca a verlo llorar.
            if (ronda.resultadoFinal == "pierde" && Time.time - ronda.momentoFin > segundosAntesDelLlanto) return tomaLlanto();
            if (ronda.celebracion != null && ronda.celebracion.activa) return tomaTrato(ronda.celebracion);
            return general();
        }

        foreach (Juez j in ronda.jueces)
            if (j != null && j.saliendo) return tomaSalida(j);

        var m = ronda.mensajeActual;
        if (m != null && dialogo != null && (dialogo.ocupado || dialogo.pidiendo))
        {
            Juez juez = ronda.juezPorClave(m.clave);
            return juez != null ? tomaJuez(juez) : tomaEmprendedor(0.17f, "habla-emprendedor");
        }
        return tomaJueces(0f, "esperando");
    }

    // ---------- Tomas ----------

    Toma general()
    {
        return new Toma { nombre = "general", pos = posGeneral, mira = miraGeneral, fov = fovGeneral };
    }

    Toma tomaEmprendedor(float lado, string nombre)
    {
        if (emprendedor == null) return general();
        Bounds b = limites(emprendedor.gameObject);
        Vector3 frente = (emprendedor.transform.forward + Vector3.back * 0.35f).normalized;
        // Ocupa ~60 % del alto visible (la caja de diálogo tapa la parte de abajo).
        return encuadre(nombre, b.center, frente, b.size.y / 0.6f, 0.9f, lado, 40f, 0.1f);
    }

    // Los dos que cerraron el trato, de lado, con espacio arriba para el letrero de "¡Ganaste!".
    Toma tomaTrato(Celebracion c)
    {
        Vector3 frente = c.frente;   // de lado, así ninguno tapa al otro
        return encuadre(c.bailando ? "trato-baile" : "trato", c.centro, frente.normalized, c.bailando ? 5.2f : 4.6f, 0.9f, 0f, 40f, -0.16f);
    }

    Toma tomaLlanto()
    {
        if (emprendedor == null) return general();
        Bounds b = limites(emprendedor.gameObject);
        Vector3 frente = (emprendedor.transform.forward + Vector3.back * 0.35f).normalized;
        // Centrado y un poco arriba: abajo en medio va el botón de Reintentar.
        return encuadre("llora", b.center, frente, b.size.y / 0.4f, 0.6f, 0f, 36f, 0.13f);
    }

    Toma tomaJuez(Juez j)
    {
        Bounds b = limites(j.gameObject);
        // De frente al juez, perpendicular a la fila de jueces, para que ningún otro lo tape.
        return encuadre("habla-" + j.name, b.center, j.transform.forward, b.size.y / 0.5f, 0.8f, -0.17f, 38f, 0.1f);
    }

    Toma tomaJueces(float lado, string nombre)
    {
        Bounds b = new Bounds();
        Vector3 frente = Vector3.zero;
        bool primero = true;
        foreach (Juez j in ronda.jueces)
        {
            if (j == null || !j.gameObject.activeInHierarchy) continue;
            Bounds bj = limites(j.gameObject);
            if (primero) { b = bj; primero = false; } else b.Encapsulate(bj);
            frente += j.transform.forward;
        }
        if (primero) return general();
        // La fila de jueces va en diagonal: el ancho que se ve es su largo más grande.
        float largo = Mathf.Max(b.size.x, b.size.z) + 1.2f;
        return encuadreAncho(nombre, b.center, (frente.normalized + Vector3.back * 0.25f).normalized, largo / 0.62f, 1.3f, lado, 46f);
    }

    Toma tomaSalida(Juez quien)
    {
        // Desde el frente-derecha (así ningún otro juez lo tapa) y siguiéndolo mientras camina.
        Vector3 centro = Vector3.zero;
        int n = 0;
        foreach (Juez j in ronda.jueces)
            if (j != null) { centro += posicionMesa(j); n++; }
        centro = centro / Mathf.Max(1, n);
        Vector3 pos = centro + new Vector3(4.2f, 2.3f, -7.2f);
        Vector3 mira = Vector3.Lerp(centro + Vector3.up * 1.0f, quien.transform.position + Vector3.up * 1.1f, 0.7f);
        return new Toma { nombre = "salida", pos = pos, mira = mira, fov = 48f };
    }

    static Vector3 posicionMesa(Juez j) => j.posicionInicial;

    Toma tomaPantalla()
    {
        if (pantalla == null) return general();
        var canvas = pantalla.GetComponentInChildren<Canvas>();
        Vector3 centro; float ancho; Vector3 frente;
        if (canvas != null)
        {
            var r = (RectTransform)canvas.transform;
            var esquinas = new Vector3[4];
            r.GetWorldCorners(esquinas);
            centro = (esquinas[0] + esquinas[2]) * 0.5f;
            ancho = Vector3.Distance(esquinas[0], esquinas[3]);
            frente = -r.forward;   // el canvas mira hacia la cámara
        }
        else
        {
            Bounds b = limites(pantalla.gameObject);
            centro = b.center; ancho = b.size.x; frente = Vector3.back;
        }
        return encuadreAncho("libre-pantalla", centro, (frente + Vector3.left * 0.15f).normalized, ancho / 0.36f, 0.3f, 0f, 42f);
    }

    // ---------- Encuadres ----------

    // Sujeto de cierto alto que debe llenar el cuadro. lado > 0: sujeto a la derecha; < 0: a la izquierda.
    // subir: sube al sujeto en el cuadro (fracción del alto) para dejar sitio a la caja de diálogo.
    Toma encuadre(string nombre, Vector3 centro, Vector3 frente, float altoVisible, float altura, float lado, float fov, float subir)
    {
        float d = altoVisible / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
        return armar(nombre, centro, frente, d, altura, lado, fov, subir);
    }

    // Igual, pero el sujeto debe llenar cierto ancho.
    Toma encuadreAncho(string nombre, Vector3 centro, Vector3 frente, float anchoVisible, float altura, float lado, float fov)
    {
        float aspecto = cam.aspect > 0f ? cam.aspect : 16f / 9f;
        float fovH = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspecto);
        float d = anchoVisible / (2f * Mathf.Tan(fovH * 0.5f));
        return armar(nombre, centro, frente, d, altura, lado, fov, 0.05f);
    }

    Toma armar(string nombre, Vector3 centro, Vector3 frente, float d, float altura, float lado, float fov, float subir)
    {
        frente.y = 0f;
        frente.Normalize();
        Vector3 pos = centro + frente * d + Vector3.up * altura;
        Vector3 dir = (centro - pos).normalized;
        Vector3 derecha = Vector3.Cross(Vector3.up, dir).normalized;
        float aspecto = cam.aspect > 0f ? cam.aspect : 16f / 9f;
        float altoVista = 2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * d;
        float anchoVista = altoVista * aspecto;
        Vector3 mira = centro - derecha * (anchoVista * lado) - Vector3.up * (altoVista * subir);
        return new Toma { nombre = nombre, pos = pos, mira = mira, fov = fov };
    }

    static Bounds limites(GameObject g)
    {
        // Solo el cuerpo: las partículas (lágrimas) no cuentan para el encuadre.
        bool hay = false;
        Bounds b = new Bounds(g.transform.position, Vector3.one);
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!hay) { b = r.bounds; hay = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
