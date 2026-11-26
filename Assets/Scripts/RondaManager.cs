using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// Controla la ronda y el turno. Recibe los mensajes del Servicio y actualiza
// el diálogo (estilo novela visual), los jueces, el marcador, la pantalla y el resultado.
public class RondaManager : MonoBehaviour
{
    public int ronda = 1;
    public string idioma = "es";      // idioma en que hablan los agentes en esta sesión
    public int turno = 0;
    public bool terminada = false;
    public string resultadoFinal = "";   // gana | pierde | sin_decision (cuando terminada)
    public float momentoFin;             // Time.time en que terminó la sesión

    public Juez[] jueces;
    public Marcador marcador;
    public Resultado resultado;
    public Pantalla pantalla;
    public Emprendedor emprendedor;
    public ServicioCliente servicio;
    public DialogoNovela dialogo;


    // Toda la conversación recibida, para el panel de control.
    public readonly List<MensajeServicio> conversacion = new List<MensajeServicio>();
    public SesionServicio ultimaSesion { get; private set; }
    public MensajeServicio mensajeActual { get; private set; }   // el que está en la caja ahora (para la cámara)

    readonly Queue<MensajeServicio> pendientes = new Queue<MensajeServicio>();
    Sprite retratoEmprendedor, retratoFinanciero, retratoTecnologico, retratoMercado;

    void Awake()
    {
        if (pantalla == null) pantalla = FindFirstObjectByType<Pantalla>(FindObjectsInactive.Include);
        if (emprendedor == null) emprendedor = FindFirstObjectByType<Emprendedor>(FindObjectsInactive.Include);
        if (servicio == null) servicio = GetComponent<ServicioCliente>();
        if (servicio == null) servicio = gameObject.AddComponent<ServicioCliente>();
        if (dialogo == null) dialogo = GetComponent<DialogoNovela>();
        if (dialogo == null) dialogo = gameObject.AddComponent<DialogoNovela>();
        retratoEmprendedor = Resources.Load<Sprite>("Retratos/emprendedor");
        retratoFinanciero = Resources.Load<Sprite>("Retratos/financiero");
        retratoTecnologico = Resources.Load<Sprite>("Retratos/tecnologico");
        retratoMercado = Resources.Load<Sprite>("Retratos/mercado");
        // La pantalla trae la idea de ejemplo de la escena: se cambia por la del formulario.
        // Con ideas largas el texto se achica para no salirse de la pantalla.
        if (pantalla != null && pantalla.textoDetalle != null)
        {
            pantalla.textoDetalle.fontSizeMax = pantalla.textoDetalle.fontSize;
            pantalla.textoDetalle.fontSizeMin = 20f;
            pantalla.textoDetalle.enableAutoSizing = true;
        }
        mostrarIdea("", "", "", "", "");
        celebracion = GetComponent<Celebracion>();
        if (celebracion == null) celebracion = gameObject.AddComponent<Celebracion>();
        if (GetComponent<CamaraCinematica>() == null) gameObject.AddComponent<CamaraCinematica>();
        if (GetComponent<MusicaFondo>() == null) gameObject.AddComponent<MusicaFondo>();
        if (GetComponent<LanzadorAgentes>() == null) gameObject.AddComponent<LanzadorAgentes>();
        if (GetComponent<FormularioIdea>() == null) gameObject.AddComponent<FormularioIdea>();
    }

    void OnEnable()
    {
        servicio.alRecibirMensaje += recibirMensaje;
        servicio.alRecibirSesion += recibirSesion;
    }

    void OnDisable()
    {
        servicio.alRecibirMensaje -= recibirMensaje;
        servicio.alRecibirSesion -= recibirSesion;
    }

    void recibirMensaje(MensajeServicio m)
    {
        conversacion.Add(m);
        pendientes.Enqueue(m);
    }

    void recibirSesion(SesionServicio s)
    {
        // Si la pantalla ya muestra esa idea (la escribió el formulario), se deja como está:
        // así no se cambia el texto en español por la ficha en inglés del notebook.
        bool ideaNueva = s.idea != null && !string.IsNullOrEmpty(s.idea.nombre) &&
                         (pantalla == null || pantalla.nombre != s.idea.nombre);
        ultimaSesion = s;
        if (ideaNueva) mostrarIdea(s.idea.nombre, s.idea.descripcion, s.idea.mercado, s.idea.traccion, s.idea.inversion);
    }

    // Pone la idea en la pantalla grande. Vacío = texto de ayuda.
    public void mostrarIdea(string nombre, string descripcion, string mercado, string traccion, string inversion)
    {
        if (pantalla == null) return;
        nombre = string.IsNullOrWhiteSpace(nombre) ? "Tu idea de negocio" : nombre;
        string guion(string v) => string.IsNullOrWhiteSpace(v) ? "—" : v;
        if (pantalla.nombre == nombre && pantalla.descripcion == guion(descripcion) && pantalla.mercado == guion(mercado) &&
            pantalla.traccion == guion(traccion) && pantalla.inversionSolicitada == guion(inversion)) return;
        pantalla.nombre = nombre;
        pantalla.descripcion = guion(descripcion);
        pantalla.mercado = guion(mercado);
        pantalla.traccion = guion(traccion);
        pantalla.inversionSolicitada = guion(inversion);
        pantalla.mostrar();
    }

    // El usuario está contestando la pregunta de un juez (en la caja de diálogo).
    public bool esperandoRespuesta => dialogo != null && dialogo.pidiendo;
    int preguntaRespondida = -1;

    // Negociación: el Servicio espera que el usuario acepte una oferta o haga una contraoferta.
    public bool esperandoDecision => !terminada && ultimaSesion != null && ultimaSesion.estado == "esperando_decision" &&
                                     ultimaSesion.turno_negociacion != decisionEnviada &&
                                     pendientes.Count == 0 && !dialogo.ocupado && !alguienSaliendo();
    int decisionEnviada = -1;
    public Celebracion celebracion { get; private set; }

    public void negociar(PeticionNegociar p, System.Action<bool, string> alTerminar)
    {
        int turno = ultimaSesion != null ? ultimaSesion.turno_negociacion : -1;
        decisionEnviada = turno;
        servicio.negociar(p, (ok, r) =>
        {
            if (!ok) decisionEnviada = -1;   // se vuelven a mostrar las ofertas
            alTerminar?.Invoke(ok, r);
        });
    }

    void Update()
    {
        if (dialogo.ocupado || alguienSaliendo()) return;   // el usuario lee, o un juez se va caminando
        if (pendientes.Count > 0)
        {
            mostrarMensaje(pendientes.Dequeue());
        }
        else if (!terminada && ultimaSesion != null && ultimaSesion.estado == "terminada")
        {
            terminar(ultimaSesion.resultado);
        }
        else if (!terminada && ultimaSesion != null && ultimaSesion.estado == "esperando_respuesta" &&
                 ultimaSesion.pregunta != preguntaRespondida)
        {
            if (!dialogo.pidiendo) pedirRespuesta(ultimaSesion.pregunta);   // le toca contestar a ese juez
        }
        else if (ultimaSesion != null && (ultimaSesion.estado == "error" || ultimaSesion.estado == "esperando_decision"))
        {
            dialogo.ocultar();         // error, o toca decidir las ofertas (FormularioIdea muestra el panel)
        }
        else if (dialogo.visible && !dialogo.pidiendo)
        {
            dialogo.esperar();         // "..." mientras el siguiente agente piensa
        }
    }

    void mostrarMensaje(MensajeServicio m)
    {
        ronda = Mathf.Max(m.ronda, 1);
        mensajeActual = m;
        Juez juez = juezPorClave(m.clave);
        string emisor = juez != null ? nombreJuez(juez.especialidad)
                      : (emprendedor != null ? emprendedor.nombre : "Emprendedor");

        // El emprendedor habla desde la izquierda y los jueces desde la derecha, como en la escena.
        dialogo.mostrar(emisor, juez != null ? retratoDe(juez.especialidad) : retratoEmprendedor, juez != null,
                        juez != null ? colorDe(juez.especialidad) : (Color)new Color32(30, 130, 110, 255),
                        textoDialogo(m.contenido, m.decision),
                        // Al terminar de leer su "me retiro", el juez se levanta y se va caminando.
                        juez != null && m.decision == "OUT" ? (System.Action)(() => { dialogo.ocultar(); juez.retirarse(); actualizar(); }) : null,
                        juez != null ? vozDe(juez.especialidad) : vozEmprendedor);

        if (juez != null)
        {
            turno++;
            if (m.decision == "INVEST" || m.decision == "ACCEPT") juez.invertir();   // hace una oferta y sigue en la mesa
            else if (m.decision != "OUT") juez.preguntar();
        }
        actualizar();
    }

    // La pregunta del juez se queda en la caja y abajo el usuario escribe su respuesta, juez por juez.
    void pedirRespuesta(int id)
    {
        MensajeServicio m = null;
        foreach (var x in conversacion) if (x.id == id) m = x;
        Juez juez = m != null ? juezPorClave(m.clave) : null;
        if (juez == null) return;
        mensajeActual = m;
        dialogo.pedirRespuesta(nombreJuez(juez.especialidad), retratoDe(juez.especialidad), true, colorDe(juez.especialidad),
                               textoDialogo(m.contenido, ""),
                               texto => enviarRespuesta(id, texto),
                               // IA: el agente escribe una respuesta en la casilla; el usuario la envía si quiere.
                               () => servicio.sugerir((ok, texto) =>
                               {
                                   if (!ok) Debug.LogWarning("No se pudo pedir la sugerencia: " + texto);
                                   dialogo.ponerSugerencia(ok ? texto : "");
                               }));
    }

    void enviarRespuesta(int id, string texto)
    {
        preguntaRespondida = id;
        servicio.responder(texto, false, (ok, r) =>
        {
            if (ok) return;
            Debug.LogWarning("No se pudo enviar la respuesta: " + r);
            preguntaRespondida = -1;   // se vuelve a pedir
        });
    }

    bool alguienSaliendo()
    {
        foreach (Juez j in jueces)
            if (j != null && j.saliendo) return true;
        return false;
    }

    // Texto completo para el diálogo: sin la línea DECISION ni los ** de markdown.
    string textoDialogo(string texto, string decision)
    {
        // La línea DECISION puede venir sola o pegada al final de la pregunta: se quita esté donde esté.
        // Si es una oferta (DECISION: INVEST (amount: ...; equity: ...; conditions: ...)) se guardan los términos.
        var mt = Regex.Match(texto ?? "", @"(?i)DECISION:\s*\**\s*INVEST\**\s*\(?([^)\n]*)\)?");
        string terminos = mt.Success ? terminosOferta(mt.Groups[1].Value).Replace("<", "‹") : "";
        texto = Regex.Replace(texto ?? "", @"(?i)\**\s*DECISION:\s*\**\s*(INVEST|OUT|QUESTION|ACCEPT)\b[^\n]*", "");
        texto = texto.Replace("**", "").Replace("<", "‹");
        texto = Regex.Replace(texto, @"[ \t]+", " ");
        texto = Regex.Replace(texto, @"\s*\n\s*", "\n").Trim();
        bool es = idioma == "es";
        if (decision == "INVEST")
            texto += "\n<color=#1E8C46>" + (terminos.Length > 0 ? (es ? "Mi oferta: " : "My offer: ") + terminos : (es ? "¡Invierto!" : "I'm in!")) + "</color>";
        else if (decision == "ACCEPT") texto += "\n<color=#1E8C46>" + (es ? "¡Acepto tu contraoferta!" : "I accept your counteroffer!") + "</color>";
        else if (decision == "OUT") texto += "\n<color=#C83C3C>" + (es ? "Me retiro." : "I'm out.") + "</color>";
        return texto;
    }

    // "amount: MXN 1,200,000; equity: 20%; conditions: cerrar 2 pilotos" -> "MXN 1,200,000 por 20% (cerrar 2 pilotos)"
    string terminosOferta(string t)
    {
        var monto = Regex.Match(t, @"(?i)amount\s*:\s*([^;)\n]+)");
        var parte = Regex.Match(t, @"(?i)equity\s*:\s*([\d.,]+\s*%)");
        var cond = Regex.Match(t, @"(?i)conditions\s*:\s*([^)\n]+)");
        if (!monto.Success && !parte.Success) return t.Trim();
        bool es = idioma == "es";
        string s = (monto.Success ? monto.Groups[1].Value.Trim().TrimEnd('.', ',', ';') : "") +
                   (parte.Success ? (es ? " por " : " for ") + parte.Groups[1].Value.Replace(" ", "") : "");
        string c = cond.Success ? cond.Groups[1].Value.Trim().TrimEnd('.') : "";
        if (c.Length > 0 && !Regex.IsMatch(c, @"(?i)^(none|ninguna|sin condiciones|no conditions|-)$")) s += " (" + c + ")";
        return s.Trim();
    }

    // Voz de cada personaje (tono en Hz): el financiero grave, las juezas agudas, el emprendedor en medio.
    public VozAnimalese.Perfil vozEmprendedor = new VozAnimalese.Perfil(190f);
    public VozAnimalese.Perfil vozFinanciero = new VozAnimalese.Perfil(120f, 0.05f, 0.085f);
    public VozAnimalese.Perfil vozTecnologico = new VozAnimalese.Perfil(290f, 0.08f, 0.065f);
    public VozAnimalese.Perfil vozMercado = new VozAnimalese.Perfil(360f, 0.07f, 0.07f);

    VozAnimalese.Perfil vozDe(Especialidad e)
    {
        switch (e)
        {
            case Especialidad.financiero: return vozFinanciero;
            case Especialidad.tecnologico: return vozTecnologico;
            default: return vozMercado;
        }
    }

    Sprite retratoDe(Especialidad e)
    {
        switch (e)
        {
            case Especialidad.financiero: return retratoFinanciero;
            case Especialidad.tecnologico: return retratoTecnologico;
            default: return retratoMercado;
        }
    }

    static Color colorDe(Especialidad e)
    {
        switch (e)
        {
            case Especialidad.financiero: return new Color32(40, 130, 70, 255);
            case Especialidad.tecnologico: return new Color32(50, 90, 190, 255);
            default: return new Color32(190, 100, 30, 255);
        }
    }

    public Juez juezPorClave(string clave)
    {
        Especialidad e;
        switch (clave)
        {
            case "financial": e = Especialidad.financiero; break;
            case "technical": e = Especialidad.tecnologico; break;
            case "market": e = Especialidad.mercado; break;
            default: return null;
        }
        foreach (Juez j in jueces)
            if (j != null && j.especialidad == e) return j;
        return null;
    }

    public static string nombreJuez(Especialidad e)
    {
        switch (e)
        {
            case Especialidad.financiero: return "Juez financiero";
            case Especialidad.tecnologico: return "Juez tecnológico";
            default: return "Juez de mercado";
        }
    }

    public void actualizar()
    {
        int activos = 0;
        foreach (Juez j in jueces)
            if (j != null && j.estado != EstadoJuez.invirtio && j.estado != EstadoJuez.retirado) activos++;

        if (marcador != null)
        {
            marcador.ronda = ronda;
            marcador.juecesActivos = activos;
            marcador.actualizar();
        }
        // El final lo decide Update cuando el usuario termina de leer el último mensaje.
    }

    // Termina con el resultado que mandó el Servicio: si hubo trato, celebración; si nadie invirtió, llanto.
    public void terminar(string resultadoServicio)
    {
        terminada = true;
        dialogo.ocultar();
        momentoFin = Time.time;
        resultadoFinal = resultadoServicio == "gana" || resultadoServicio == "pierde" ? resultadoServicio : "sin_decision";
        if (resultado != null)
        {
            resultado.tipo = resultadoFinal == "gana" ? TipoResultado.gana : resultadoFinal == "pierde" ? TipoResultado.pierde : TipoResultado.sin_decision;
            resultado.mostrar();
        }
        if (resultadoFinal == "gana")
        {
            Juez socio = ultimaSesion != null && ultimaSesion.trato != null ? juezPorClave(ultimaSesion.trato.clave) : null;
            if (socio == null)
                foreach (Juez j in jueces) if (j != null && j.estado == EstadoJuez.invirtio && j.gameObject.activeInHierarchy) { socio = j; break; }
            if (socio != null) celebracion.iniciar(socio);
        }
        else if (resultadoFinal == "pierde" && emprendedor != null) emprendedor.llorar();
    }

    // El trato que se cerró (para la interfaz). Vacío si no hubo.
    public string textoTrato()
    {
        var t = ultimaSesion != null ? ultimaSesion.trato : null;
        if (t == null || string.IsNullOrEmpty(t.clave)) return "";
        Juez j = juezPorClave(t.clave);
        bool es = idioma == "es";
        string quien = j != null ? nombreJuez(j.especialidad) : t.juez;
        return (es ? "Trato con el " + quien.ToLowerInvariant() + ": " : "Deal with the " + quien + ": ") + t.monto + (es ? " por " : " for ") + t.porcentaje;
    }

    // Deja la escena como al inicio: jueces en la mesa, sin resultado y sin mensajes.
    public void reiniciarEscena()
    {
        pendientes.Clear();
        conversacion.Clear();
        mensajeActual = null;
        ultimaSesion = null;
        terminada = false;
        resultadoFinal = "";
        preguntaRespondida = -1;
        decisionEnviada = -1;
        if (celebracion != null) celebracion.detener();
        if (emprendedor != null) emprendedor.dejarDeLlorar();
        ronda = 1;
        turno = 0;
        foreach (Juez j in jueces)
            if (j != null) j.volverALaMesa();
        if (resultado != null) resultado.gameObject.SetActive(false);
        dialogo.ocultar();
        actualizar();
    }

    public void iniciarSesion(PeticionIniciar peticion, System.Action<bool, string> alTerminar)
    {
        reiniciarEscena();
        idioma = peticion.idioma;
        servicio.iniciarSesion(peticion, alTerminar);
    }

    public void reiniciar(System.Action<bool, string> alTerminar)
    {
        reiniciarEscena();
        servicio.reiniciar(alTerminar);
    }
}
