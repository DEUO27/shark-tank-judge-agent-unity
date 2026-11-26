using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Mensajes que se mandan y reciben del Servicio (notebook 4). Los nombres coinciden con el JSON.
[Serializable]
public class IdeaNegocio
{
    public string name = "";
    public string description = "";
    public string target_market = "";
    public string revenue_model = "";
    public string current_traction = "";
    public string investment_needed = "";
    public string use_of_funds = "";
    public string pitch = "";   // opcional: el pitch escrito por el usuario
}

[Serializable]
public class PeticionIniciar
{
    public bool usar_idea_por_defecto = true;
    public IdeaNegocio idea = new IdeaNegocio();
    public string idioma = "es";   // "es" o "en": idioma en que hablan los agentes
}

[Serializable]
public class MensajeServicio
{
    public int id;
    public string rol;        // "Entrepreneur", "Judge (Financial)", ...
    public string clave;      // "", "financial", "technical", "market"
    public string contenido;
    public string decision;   // "", "INVEST", "OUT", "QUESTION"
    public int ronda;
}

[Serializable]
public class JuezServicio
{
    public string clave;
    public string estado;     // "active", "out", "invested"
}

[Serializable]
public class IdeaResumen
{
    public string nombre;
    public string descripcion;
    public string mercado;
    public string traccion;
    public string inversion;
}

[Serializable]
public class SesionServicio
{
    public string estado;     // "esperando", "corriendo", "terminada", "error"
    public int ronda;
    public JuezServicio[] jueces;
    public MensajeServicio[] mensajes;
    public string resultado;  // "", "gana", "pierde", "sin_decision"
    public string invirtio;
    public string error;
    public IdeaResumen idea;
    public int total_mensajes;
}

// Habla con el Servicio por HTTP: revisa la conexión, inicia la sesión y consulta el historial.
public class ServicioCliente : MonoBehaviour
{
    public string urlServicio = "http://localhost:8000";
    public float intervaloConsulta = 1.5f;
    public float intervaloConexion = 3f;

    public bool conectado { get; private set; }
    public bool enSesion { get; private set; }
    public string ultimoError { get; private set; } = "";

    public event Action<MensajeServicio> alRecibirMensaje;
    public event Action<SesionServicio> alRecibirSesion;

    int siguienteMensaje = 0;

    void OnEnable()
    {
        StartCoroutine(revisarConexion());
        StartCoroutine(consultarHistorial());
    }

    UnityWebRequest crear(string metodo, string ruta, string json = null)
    {
        var req = new UnityWebRequest(urlServicio.Trim().TrimEnd('/') + ruta, metodo);
        req.downloadHandler = new DownloadHandlerBuffer();
        if (json != null)
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.SetRequestHeader("Content-Type", "application/json");
        }
        req.SetRequestHeader("ngrok-skip-browser-warning", "true");
        req.timeout = 20;
        return req;
    }

    static string errorDe(UnityWebRequest req)
    {
        string cuerpo = req.downloadHandler != null ? req.downloadHandler.text : "";
        return string.IsNullOrEmpty(cuerpo) ? req.error : req.error + ": " + cuerpo;
    }

    IEnumerator revisarConexion()
    {
        while (true)
        {
            using (var req = crear("GET", "/estado"))
            {
                yield return req.SendWebRequest();
                conectado = req.result == UnityWebRequest.Result.Success;
                if (!conectado) ultimoError = errorDe(req);
            }
            yield return new WaitForSeconds(intervaloConexion);
        }
    }

    IEnumerator consultarHistorial()
    {
        while (true)
        {
            if (enSesion)
            {
                using (var req = crear("GET", "/consultar_historial?desde=" + siguienteMensaje))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && enSesion)
                    {
                        var sesion = JsonUtility.FromJson<SesionServicio>(req.downloadHandler.text);
                        if (sesion.mensajes != null)
                            foreach (var m in sesion.mensajes)
                                if (m.id >= siguienteMensaje)
                                {
                                    siguienteMensaje = m.id + 1;
                                    alRecibirMensaje?.Invoke(m);
                                }
                        alRecibirSesion?.Invoke(sesion);
                        if (sesion.estado == "terminada" || sesion.estado == "error") enSesion = false;
                    }
                    else if (req.result != UnityWebRequest.Result.Success) ultimoError = errorDe(req);
                }
            }
            yield return new WaitForSeconds(intervaloConsulta);
        }
    }

    // Manda la idea al Servicio y empieza a consultar el historial.
    public void iniciarSesion(PeticionIniciar peticion, Action<bool, string> alTerminar)
    {
        StartCoroutine(enviar("POST", "/iniciar_pitch", JsonUtility.ToJson(peticion), (ok, texto) =>
        {
            if (ok) { siguienteMensaje = 0; enSesion = true; }
            alTerminar?.Invoke(ok, texto);
        }));
    }

    // Detiene la sesión en el Servicio.
    public void reiniciar(Action<bool, string> alTerminar)
    {
        enSesion = false;
        siguienteMensaje = 0;
        StartCoroutine(enviar("POST", "/reiniciar", "{}", alTerminar));
    }

    IEnumerator enviar(string metodo, string ruta, string json, Action<bool, string> alTerminar)
    {
        using (var req = crear(metodo, ruta, json))
        {
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            if (!ok) ultimoError = errorDe(req);
            alTerminar?.Invoke(ok, ok ? req.downloadHandler.text : errorDe(req));
        }
    }
}
