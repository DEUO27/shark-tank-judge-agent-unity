using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Interfaz del usuario (uGUI, hecha por código), como un juego:
//  - Menú de inicio al centro: título, Jugar, Opciones y Salir.
//    Se maneja con el mouse o con el teclado (flechas, Enter y Esc para volver).
//  - Jugar: formulario de la idea al centro (7 campos + pitch opcional). La pantalla grande del
//    estudio muestra lo que se va escribiendo.
//  - Opciones: idioma de los agentes, voces, música, cámara y agentes en Colab.
//  - Durante y después de la sesión: una barra arriba al centro con la conexión, la ronda y Reiniciar.
//    Si nadie invierte, una tarjeta al centro para volver al menú.
//  - Negociación: las ofertas de los jueces en tarjetas (Aceptar / Contraofertar).
//  - Al cerrar el trato: "¡GANASTE!" arriba, mientras se dan la mano y luego bailan.
public class FormularioIdea : MonoBehaviour
{
    public IdeaNegocio idea = new IdeaNegocio();

    // Colores: oscuro, con los marcos pixelados de la caja de diálogo (borde claro y línea azul)
    static readonly Color fondoPanel = new Color32(18, 20, 38, 252);
    static readonly Color fondoCampo = new Color32(34, 38, 68, 255);
    static readonly Color bordeCampo = new Color32(88, 120, 200, 255);
    static readonly Color cian = new Color32(0, 214, 230, 255);
    static readonly Color rosa = new Color32(236, 64, 150, 255);
    static readonly Color textoClaro = new Color32(240, 242, 255, 255);
    static readonly Color textoSuave = new Color32(160, 170, 210, 255);
    static readonly Color textoSobreEscena = new Color32(245, 246, 255, 255);   // texto directo sobre la escena 3D
    static readonly Color verde = new Color32(70, 220, 120, 255);
    static readonly Color amarillo = new Color32(255, 200, 60, 255);
    static readonly Color rojo = new Color32(255, 90, 90, 255);

    RondaManager ronda;
    ServicioCliente servicio;
    LanzadorAgentes lanzador;
    DialogoNovela dialogo;
    TMP_FontAsset fuenteFuerte, fuenteNormal;
    Sprite redondo, anillo, pildora;

    CanvasGroup grupoFormulario, grupoBarra;
    RectTransform panel;
    TMP_InputField campoNombre, campoDescripcion, campoMercado, campoIngresos, campoTraccion, campoInversion, campoFondos, campoPitch, campoUrl;
    TMP_InputField[] orden;
    TextMeshProUGUI textoConexion, textoUrlNgrok, aviso, textoBarra, textoConexionBarra, textoColab;
    CamaraCinematica camara;
    MusicaFondo musica;
    Image rayaVoces, rayaMusica, rayaCamara, iconoVoces, iconoMusica, iconoCamara;
    Image puntoConexion, puntoBarra;
    Button botonIniciar;
    GameObject avanzado;
    bool enviando, usarColab;
    string idioma = "es";
    float mostrarFormulario = 1f;

    enum Vista { Menu, Idea, Opciones }
    Vista vista = Vista.Menu;
    bool seleccionar = true, sinSesionAntes = true;
    CanvasGroup grupoMenu, grupoOpciones, grupoFondo;
    RectTransform tituloMenu;
    Button botonJugar, botonRapido, botonVolverOpciones, botonAlMenu;
    TextMeshProUGUI textoConexionMenu, textoVocesOp, textoMusicaOp, textoCamaraOp;
    Image puntoMenu;
    readonly List<Image> fondosEs = new List<Image>(), fondosEn = new List<Image>();
    readonly List<TextMeshProUGUI> letrasEs = new List<TextMeshProUGUI>(), letrasEn = new List<TextMeshProUGUI>();

    // Negociación y victoria
    class Tarjeta
    {
        public GameObject raiz, vistaOferta, vistaContra;
        public Image retrato, borde;
        public TextMeshProUGUI nombre, monto, porcentaje, condiciones;
        public TMP_InputField campoMonto, campoPorcentaje, campoMensaje;
        public string clave;
    }
    readonly List<Tarjeta> tarjetas = new List<Tarjeta>();
    CanvasGroup grupoNegociacion, grupoVictoria;
    TextMeshProUGUI avisoNegociacion, textoVictoriaTrato;
    Button botonVictoriaMenu;
    bool negociacionVisibleAntes;


    CanvasGroup grupoReintentar;
    TextMeshProUGUI textoReintentarTitulo;

    const string claveUrl = "ServicioURL";

    void Awake()
    {
        ronda = GetComponent<RondaManager>();
        servicio = GetComponent<ServicioCliente>();
        lanzador = GetComponent<LanzadorAgentes>();
        dialogo = GetComponent<DialogoNovela>();
        camara = GetComponent<CamaraCinematica>();
        musica = GetComponent<MusicaFondo>();
        fuenteFuerte = Resources.Load<TMP_FontAsset>("Fuentes/Inter-SemiBold SDF");
        fuenteNormal = Resources.Load<TMP_FontAsset>("Fuentes/Inter-Regular SDF");
        if (fuenteFuerte == null) fuenteFuerte = TMP_Settings.defaultFontAsset;
        if (fuenteNormal == null) fuenteNormal = TMP_Settings.defaultFontAsset;
        redondo = Sprites.marco(true);     // recuadro lleno estilo caja de diálogo
        anillo = Sprites.marco(false);     // solo el marco
        pildora = Sprites.marco(true);
        asegurarEventSystem();
        construir();
    }

    // ---------- Lógica ----------

    void Update()
    {
        bool sinSesion = ronda.ultimaSesion == null && !servicio.enSesion && !enviando;
        var es = EventSystem.current;
        if (sinSesion && !sinSesionAntes) seleccionar = true;                       // volvió a los menús
        if (!sinSesion && sinSesionAntes && es != null) es.SetSelectedGameObject(null);   // Espacio/Enter son para el diálogo
        sinSesionAntes = sinSesion;

        mostrarFormulario = Mathf.MoveTowards(mostrarFormulario, sinSesion ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        float t = Mathf.SmoothStep(0f, 1f, mostrarFormulario);
        grupoFondo.alpha = t;
        grupoBarra.alpha = 1f - t;
        grupoBarra.interactable = grupoBarra.blocksRaycasts = t < 0.05f;
        mostrar(grupoMenu, sinSesion && vista == Vista.Menu);
        mostrar(grupoFormulario, sinSesion && vista == Vista.Idea);
        mostrar(grupoOpciones, sinSesion && vista == Vista.Opciones);
        tituloMenu.anchoredPosition = new Vector2(0f, Mathf.Sin(Time.unscaledTime * 1.3f) * 6f);

        // Esc vuelve al menú; al cambiar de pantalla se elige el primer botón (para usar el teclado).
        var tecla = Keyboard.current;
        if (sinSesion && vista != Vista.Menu && tecla != null && tecla.escapeKey.wasPressedThisFrame) irA(Vista.Menu);
        if (seleccionar && es != null)
        {
            GameObject primero = null;
            if (vista == Vista.Menu && grupoMenu.interactable) primero = botonJugar.gameObject;
            else if (vista == Vista.Opciones && grupoOpciones.interactable) primero = botonVolverOpciones.gameObject;
            else if (vista == Vista.Idea && grupoFormulario.interactable) primero = campoNombre.gameObject;
            if (primero != null) { es.SetSelectedGameObject(primero); seleccionar = false; }
        }

        actualizarConexion();
        botonIniciar.interactable = servicio.conectado && sinSesion && !string.IsNullOrWhiteSpace(campoNombre.text);

        // Barra durante la sesión
        if (ronda.terminada && ronda.ultimaSesion != null)
        {
            string r = ronda.ultimaSesion.resultado == "gana" ? "<color=#46DC78>GANA</color>"
                     : ronda.ultimaSesion.resultado == "pierde" ? "<color=#FF5A5A>PIERDE</color>" : "SIN DECISIÓN";
            textoBarra.text = "Ronda " + ronda.ronda + "  ·  Resultado: " + r;
        }
        else
        {
            textoBarra.text = "Ronda " + Mathf.Max(1, ronda.ronda) + "  ·  <color=#A0AAD2>Espacio, Enter o clic en la caja para avanzar</color>";
        }
        if (!sinSesion && ronda.esperandoRespuesta)
            textoBarra.text = "Ronda " + Mathf.Max(1, ronda.ronda) + "  ·  <color=#A0AAD2>Te toca responder</color>";

        // Negociación: tarjetas con las ofertas
        bool decidir = !sinSesion && ronda.esperandoDecision;
        mostrar(grupoNegociacion, decidir);
        if (decidir && !negociacionVisibleAntes) llenarOfertas();
        negociacionVisibleAntes = decidir;
        if (decidir) textoBarra.text = "Ronda " + Mathf.Max(1, ronda.ronda) + "  ·  <color=#A0AAD2>Negociación</color>";

        // Trato cerrado: "¡GANASTE!" cuando se dan la mano
        bool gano = !sinSesion && ronda.terminada && ronda.resultadoFinal == "gana" &&
                    (ronda.celebracion == null || !ronda.celebracion.activa || ronda.celebracion.apreton) && Time.time - ronda.momentoFin > 1f;
        mostrar(grupoVictoria, gano);
        if (gano)
        {
            textoVictoriaTrato.text = ronda.textoTrato();
            if (grupoVictoria.interactable && es != null && es.currentSelectedGameObject == null) es.SetSelectedGameObject(botonVictoriaMenu.gameObject);
        }

        // Tarjeta al centro cuando nadie invirtió: regresa al menú
        bool sinInversion = ronda.terminada && ronda.ultimaSesion != null && ronda.resultadoFinal != "gana" && !enviando &&
                            Time.time - ronda.momentoFin > 2.5f;
        grupoReintentar.alpha = Mathf.MoveTowards(grupoReintentar.alpha, sinInversion ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        grupoReintentar.interactable = grupoReintentar.blocksRaycasts = sinInversion && grupoReintentar.alpha > 0.5f;
        if (sinInversion)
        {
            textoReintentarTitulo.text = ronda.resultadoFinal == "pierde" ? "No hubo trato" : "Se acabaron las rondas sin inversión";
            if (grupoReintentar.interactable && es != null && es.currentSelectedGameObject == null)
                es.SetSelectedGameObject(botonAlMenu.gameObject);   // Enter = volver al menú
        }

        bool vocesSi = dialogo != null && dialogo.vozActiva != null && dialogo.vozActiva.activa;
        bool camaraSi = camara != null && camara.activa;
        bool musicaSi = musica != null && musica.disponible && musica.activa;
        estadoIcono(iconoVoces, rayaVoces, vocesSi);
        estadoIcono(iconoCamara, rayaCamara, camaraSi);
        estadoIcono(iconoMusica, rayaMusica, musicaSi);
        textoVocesOp.text = vocesSi ? "Sí" : "No";
        textoCamaraOp.text = camaraSi ? "Cine" : "Fija";
        textoMusicaOp.text = musica == null || !musica.disponible ? "Sin archivo" : musica.activa ? "Sí" : "No";

        // Tab pasa al siguiente campo
        var teclado = Keyboard.current;
        if (teclado != null && teclado.tabKey.wasPressedThisFrame && grupoFormulario.interactable)
        {
            for (int i = 0; i < orden.Length; i++)
                if (orden[i].isFocused)
                {
                    int sig = (i + (teclado.shiftKey.isPressed ? orden.Length - 1 : 1)) % orden.Length;
                    orden[sig].Select();
                    orden[sig].ActivateInputField();
                    break;
                }
        }
    }

    void actualizarConexion()
    {
        var con = lanzador != null ? lanzador.conexion : null;
        bool local = lanzador != null && lanzador.usarAgentesLocales;
        string texto; Color color; string url = "";
        if (servicio.conectado && local && con != null && con.modo == "ngrok") { texto = "Agentes conectados por ngrok"; color = verde; url = con.ngrok; }
        else if (servicio.conectado && local && con != null && con.modo == "local") { texto = "Agentes conectados SIN ngrok"; color = amarillo; url = con.error; }
        else if (servicio.conectado) { texto = local ? "Agentes conectados" : "Conectado a Colab"; color = verde; url = local ? "" : servicio.urlServicio; }
        else if (local && lanzador.trabajando) { texto = lanzador.estado; color = amarillo; }
        else if (local && !string.IsNullOrEmpty(lanzador.estado) && !lanzador.listo) { texto = lanzador.estado; color = rojo; }
        else { texto = "Conectando con los agentes..."; color = amarillo; }
        textoConexion.text = textoConexionBarra.text = textoConexionMenu.text = texto;
        puntoConexion.color = puntoBarra.color = puntoMenu.color = color;
        // En la barra de la partida solo aparece si se pierde la conexión.
        bool avisar = !servicio.conectado;
        if (puntoBarra.gameObject.activeSelf != avisar) { puntoBarra.gameObject.SetActive(avisar); textoConexionBarra.gameObject.SetActive(avisar); }
        textoUrlNgrok.text = url;
        textoUrlNgrok.gameObject.SetActive(false);
        bool sinConexion = !servicio.conectado;
        if (textoConexion.gameObject.activeSelf != sinConexion) { textoConexion.gameObject.SetActive(sinConexion); puntoConexion.gameObject.SetActive(sinConexion); }
    }

    void alCambiar()
    {
        idea.name = campoNombre.text;
        idea.description = campoDescripcion.text;
        idea.target_market = campoMercado.text;
        idea.revenue_model = campoIngresos.text;
        idea.current_traction = campoTraccion.text;
        idea.investment_needed = campoInversion.text;
        idea.use_of_funds = campoFondos.text;
        idea.pitch = campoPitch.text;
        ronda.mostrarIdea(idea.name, idea.description, idea.target_market, idea.current_traction, idea.investment_needed);
        if (!string.IsNullOrEmpty(aviso.text) && !string.IsNullOrWhiteSpace(idea.name) && !string.IsNullOrWhiteSpace(idea.description))
            aviso.text = "";
    }

    void iniciar()
    {
        alCambiar();
        if (string.IsNullOrWhiteSpace(idea.name) || string.IsNullOrWhiteSpace(idea.description))
        {
            aviso.text = "Escribe al menos el nombre y la descripción de tu idea.";
            return;
        }
        if (usarColab) PlayerPrefs.SetString(claveUrl, servicio.urlServicio);
        enviando = true;
        aviso.text = "";
        ronda.iniciarSesion(new PeticionIniciar { usar_idea_por_defecto = esEjemploSinCambios(), idea = idea, idioma = idioma, responde_usuario = true }, (ok, respuesta) =>
        {
            enviando = false;
            if (!ok) { aviso.text = "No se pudo iniciar: " + respuesta; irA(Vista.Idea); }
        });
    }

    void reiniciar()
    {
        irA(Vista.Menu);
        enviando = true;
        ronda.reiniciar((ok, respuesta) =>
        {
            enviando = false;
            aviso.text = ok ? "" : "No se pudo reiniciar en el Servicio: " + respuesta;
            alCambiar();   // la pantalla vuelve a mostrar lo que hay en el formulario
        });
    }

    // Idea de ejemplo: Puente, la idea del equipo Tokens de Neil.
    static readonly string[] ejemploPuente =
    {
        "Puente",
        "Plataforma B2B2C para estudiantes de intercambio: las universidades la compran y sus estudiantes la usan. Antes de viajar, cada estudiante se conecta con un estudiante local de la universidad destino y con un excompañero que ya hizo el intercambio ahí, para llegar conociendo a alguien y entender la cultura.",
        "Universidades con programas de intercambio. Más de 35,000 universitarios mexicanos se van de intercambio cada año, y más de 180,000 en Latinoamérica.",
        "Licencia SaaS anual para universidades (MXN 250,000 por campus al año en promedio) y modelo freemium para estudiantes con beneficios de marcas aliadas.",
        "Validamos el dolor con entrevistas a estudiantes reales, el flujo del producto está definido y buscamos socios estratégicos.",
        "MXN 1,200,000 por el 15% de la empresa",
        "Construir el MVP en 3 meses, cerrar los primeros pilotos con oficinas de intercambio y escalar a más campus.",
    };

    // Pitch de ejemplo, en el idioma que hablen los agentes. Solo usa datos de la ficha de Puente.
    const string pitchPuenteEs = "Jueces, buenas tardes. Somos Tokens de Neil, del Tec de Monterrey, y les traemos Puente.\n\nUno de nosotros se fue de intercambio a Alemania. El metro y la lavandería los resolvió en dos días. Lo que casi lo hace rendirse fue otra cosa: sentir que la gente era fría y no tener a nadie a quién preguntarle por qué. Cada año más de 35,000 universitarios mexicanos se van de intercambio, y más de 180,000 en Latinoamérica.\n\nPuente conecta a cada estudiante, antes de subirse al avión, con dos personas reales: un estudiante local y un excompañero que ya vivió ese mismo intercambio. Llega conociendo a alguien.\n\nLo pagan las universidades: una licencia anual de 250,000 pesos por campus. Con solo 8 campus el primer año facturaríamos 2 millones de pesos con 82% de margen bruto; es una proyección, no ventas de hoy.\n\nPedimos 1.2 millones de pesos por el 15% para construir el MVP en tres meses y cerrar los primeros pilotos.\n\nEl próximo estudiante que se vaya del país no tiene por qué sentirse solo. ¿Quién de ustedes quiere construir este Puente con nosotros?";
    const string pitchPuenteEn = "Good afternoon, judges. We are Tokens de Neil, from Tec de Monterrey, and we bring you Puente.\n\nOne of us went on exchange to Germany. The metro and the laundry took him two days to figure out. What almost made him quit was something else: feeling that people were cold, and having nobody to ask why. Every year more than 35,000 Mexican university students go on exchange, and more than 180,000 across Latin America.\n\nPuente connects every student, before they board the plane, with two real people: a local student and a former classmate who already lived that same exchange. They arrive already knowing someone.\n\nUniversities pay for it: an annual license of MXN 250,000 per campus. With just 8 campuses in year one we would bill MXN 2 million at an 82% gross margin; that is a projection, not today's revenue.\n\nWe are asking for MXN 1.2 million for 15% to build the MVP in three months and close our first pilots.\n\nThe next student who leaves the country does not have to feel alone. Who among you wants to build this Puente with us?";
    static string pitchPuente(string idioma) => idioma == "en" ? pitchPuenteEn : pitchPuenteEs;

    void usarEjemplo()
    {
        campoNombre.text = ejemploPuente[0];
        campoDescripcion.text = ejemploPuente[1];
        campoMercado.text = ejemploPuente[2];
        campoIngresos.text = ejemploPuente[3];
        campoTraccion.text = ejemploPuente[4];
        campoInversion.text = ejemploPuente[5];
        campoFondos.text = ejemploPuente[6];
        campoPitch.text = pitchPuente(idioma);
        alCambiar();
    }

    // Si el formulario sigue igual al ejemplo, el emprendedor usa la ficha completa de Puente del notebook
    // (historia, cómo funciona, proyección, lo que aún no está definido...), no solo estos 7 campos.
    // El pitch puede ir vacío o ser el de ejemplo (en ese caso abre con él).
    bool esEjemploSinCambios()
    {
        var campos = new[] { campoNombre, campoDescripcion, campoMercado, campoIngresos, campoTraccion, campoInversion, campoFondos };
        for (int i = 0; i < campos.Length; i++)
            if (campos[i].text.Trim() != ejemploPuente[i]) return false;
        string pitch = campoPitch.text.Trim();
        return pitch.Length == 0 || pitch == pitchPuenteEs || pitch == pitchPuenteEn;
    }

    void elegirIdioma(string nuevo)
    {
        idioma = nuevo == "en" ? "en" : "es";
        PlayerPrefs.SetString("IdiomaAgentes", idioma);
        // Si el pitch es el de ejemplo, se cambia al idioma elegido.
        if (campoPitch != null && (campoPitch.text == pitchPuenteEs || campoPitch.text == pitchPuenteEn))
            campoPitch.text = pitchPuente(idioma);
        foreach (var f in fondosEs) f.color = idioma == "es" ? cian : fondoCampo;
        foreach (var f in fondosEn) f.color = idioma == "en" ? cian : fondoCampo;
        foreach (var l in letrasEs) l.color = idioma == "es" ? fondoPanel : textoSuave;
        foreach (var l in letrasEn) l.color = idioma == "en" ? fondoPanel : textoSuave;
    }

    void cambiarColab()
    {
        usarColab = !usarColab;
        textoColab.text = usarColab ? "Usando agentes en Colab" : "Usar agentes en Colab";
        campoUrl.transform.parent.gameObject.SetActive(usarColab);
        if (lanzador != null) lanzador.usarAgentesLocales = !usarColab;
        if (usarColab)
        {
            if (PlayerPrefs.HasKey(claveUrl)) campoUrl.text = PlayerPrefs.GetString(claveUrl);
            servicio.urlServicio = campoUrl.text;
        }
        else if (lanzador != null) lanzador.iniciar();
    }

    void cambiarVoces()
    {
        if (dialogo != null && dialogo.vozActiva != null) dialogo.vozActiva.activa = !dialogo.vozActiva.activa;
    }

    // ---------- Construcción ----------

    void asegurarEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.transform.SetParent(transform, false);
    }

    void construir()
    {
        var raiz = new GameObject("InterfazUsuario", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        raiz.transform.SetParent(transform, false);
        var canvas = raiz.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = raiz.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        construirFondo(raiz.transform);
        construirMenu(raiz.transform);
        construirFormulario(raiz.transform);
        construirOpciones(raiz.transform);
        construirBarra(raiz.transform);
        construirReintentar(raiz.transform);
        construirNegociacion(raiz.transform);
        construirVictoria(raiz.transform);
        elegirIdioma("es");   // los agentes hablan en español

        grupoFormulario.alpha = grupoOpciones.alpha = 0f;
        grupoFormulario.gameObject.SetActive(false);
        grupoOpciones.gameObject.SetActive(false);
    }

    void construirFormulario(Transform raiz)
    {
        panel = crear("Formulario", raiz);
        panel.anchorMin = new Vector2(0.5f, 0f);
        panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(780f, -80f);
        grupoFormulario = panel.gameObject.AddComponent<CanvasGroup>();
        imagen(panel, redondo, fondoPanel);
        var borde = crear("Borde", panel); estirar(borde); imagen(borde, anillo, new Color(cian.r, cian.g, cian.b, 0.35f)).raycastTarget = false;
        var barraColor = crear("Acento", panel);
        barraColor.anchorMin = new Vector2(0f, 1f); barraColor.anchorMax = new Vector2(1f, 1f); barraColor.pivot = new Vector2(0.5f, 1f);
        barraColor.sizeDelta = new Vector2(-48f, 5f); barraColor.anchoredPosition = new Vector2(0f, -14f);
        imagen(barraColor, Sprites.degradado(rosa, cian), Color.white).raycastTarget = false;

        var col = crear("Contenido", panel);
        estirar(col, 36f, 30f, 36f, 30f);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

        // Volver al menú y letrero de conexión
        var chip = fila(col, 10f, 34f);
        var volver = boton(chip, "◀  Menú", anillo, textoClaro, () => irA(Vista.Menu), 34f, 15f);
        ancho(volver.gameObject, 110f);
        puntoConexion = punto(chip);
        textoConexion = texto(chip, "Conectando con los agentes...", fuenteFuerte, 17f, textoClaro);
        flexible(textoConexion.gameObject);
        textoUrlNgrok = texto(col, "", fuenteNormal, 14f, textoSuave);
        alto(textoUrlNgrok.gameObject, 18f);

        var titulo = texto(col, "Presenta tu idea", fuenteFuerte, 42f, textoClaro);
        alto(titulo.gameObject, 54f);
        var sub = texto(col, "Lo que escribas aparece en la pantalla del estudio. Los jueces lo leen antes de tu pitch.", fuenteNormal, 17f, textoSuave);
        alto(sub.gameObject, 46f);


        // Campos dentro de un scroll por si la pantalla es baja
        var scroll = crear("Campos", col);
        flexible(scroll.gameObject, 1f);
        var sr = scroll.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
        scroll.gameObject.AddComponent<RectMask2D>();
        var contenido = crear("Lista", scroll);
        contenido.anchorMin = new Vector2(0f, 1f); contenido.anchorMax = new Vector2(1f, 1f); contenido.pivot = new Vector2(0.5f, 1f);
        contenido.sizeDelta = Vector2.zero;
        var vl = contenido.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 12f; vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        vl.padding = new RectOffset(0, 8, 4, 8);
        contenido.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.content = contenido; sr.viewport = scroll;

        campoNombre = campo(contenido, "Nombre del negocio", "Ej. Puente", true);
        campoDescripcion = campo(contenido, "Descripción", "Qué es y qué problema resuelve", true, 7);
        var f1 = fila(contenido, 14f, 0f);
        campoMercado = campo(f1, "Mercado objetivo", "A quién le vendes");
        campoIngresos = campo(f1, "Modelo de ingresos", "Cómo ganas dinero");
        var f2 = fila(contenido, 14f, 0f);
        campoTraccion = campo(f2, "Tracción actual", "Usuarios, ventas, pilotos...");
        campoInversion = campo(f2, "Inversión solicitada", "Cuánto y por qué %");
        campoFondos = campo(contenido, "Uso de los fondos", "En qué vas a usar el dinero");
        campoPitch = campo(contenido, "Tu pitch (opcional)", "Lo que le dirías a los jueces al entrar. Si lo dejas vacío, el emprendedor lo escribe con los datos de arriba.", false, 8);
        orden = new[] { campoNombre, campoDescripcion, campoMercado, campoIngresos, campoTraccion, campoInversion, campoFondos, campoPitch };
        foreach (var c in orden) c.onValueChanged.AddListener(_ => alCambiar());

        // Aviso y botones
        aviso = texto(col, "", fuenteFuerte, 16f, rosa);
        alto(aviso.gameObject, 22f);
        var botones = fila(col, 14f, 58f);
        var ejemplo = boton(botones, "Usar ejemplo", anillo, textoClaro, usarEjemplo, 58f, 19f);
        ancho(ejemplo.gameObject, 200f);
        botonIniciar = boton(botones, "Iniciar sesión  ▶", redondo, Color.white, iniciar, 58f, 21f);
        pintar(botonIniciar.GetComponent<Image>(), rosa);
        var colores = botonIniciar.colors;
        colores.disabledColor = new Color(0.45f, 0.45f, 0.55f, 0.6f);
        botonIniciar.colors = colores;
        flexible(botonIniciar.gameObject);
    }

    void construirBarra(Transform raiz)
    {
        var barra = crear("Barra", raiz);
        barra.anchorMin = barra.anchorMax = barra.pivot = new Vector2(0.5f, 1f);
        barra.anchoredPosition = new Vector2(0f, -20f);
        grupoBarra = barra.gameObject.AddComponent<CanvasGroup>();
        imagen(barra, pildora, fondoPanel);
        var h = barra.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(22, 10, 8, 8); h.spacing = 16f; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        barra.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        barra.gameObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        puntoBarra = punto(barra);
        textoConexionBarra = texto(barra, "", fuenteFuerte, 16f, textoClaro);
        textoBarra = texto(barra, "", fuenteNormal, 16f, textoClaro);
        textoBarra.richText = true;
        textoBarra.textWrappingMode = textoConexionBarra.textWrappingMode = TextWrappingModes.NoWrap;
        puntoBarra.gameObject.SetActive(false); textoConexionBarra.gameObject.SetActive(false);
        var voces = botonIcono(barra, Iconos.voz(), cambiarVoces, false, out iconoVoces, out rayaVoces);
        var musicaBoton = botonIcono(barra, Iconos.musica(), () => { if (musica != null) musica.alternar(); }, false, out iconoMusica, out rayaMusica);
        var camaraBoton = botonIcono(barra, Iconos.camara(), () => { if (camara != null) camara.activa = !camara.activa; }, false, out iconoCamara, out rayaCamara);
        var menuBoton = botonIcono(barra, Iconos.casa(), reiniciar, true, out _, out _);
        // Tras un clic, el botón suelta el foco: así Espacio/Enter siguen avanzando el diálogo.
        foreach (var b in new[] { voces, camaraBoton, musicaBoton, menuBoton }) b.onClick.AddListener(soltarFoco);
        grupoBarra.alpha = 0f;
    }

    void construirReintentar(Transform raiz)
    {
        var tarjeta = crear("Reintentar", raiz);
        tarjeta.anchorMin = tarjeta.anchorMax = tarjeta.pivot = new Vector2(0.5f, 0.2f);
        tarjeta.sizeDelta = new Vector2(560f, 200f);
        grupoReintentar = tarjeta.gameObject.AddComponent<CanvasGroup>();
        grupoReintentar.alpha = 0f;
        grupoReintentar.interactable = grupoReintentar.blocksRaycasts = false;
        imagen(tarjeta, redondo, fondoPanel);
        var borde = crear("Borde", tarjeta); estirar(borde); imagen(borde, anillo, new Color(rosa.r, rosa.g, rosa.b, 0.55f)).raycastTarget = false;

        var col = crear("Contenido", tarjeta);
        estirar(col, 32f, 26f, 32f, 24f);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        textoReintentarTitulo = texto(col, "Ningún juez invirtió", fuenteFuerte, 26f, textoClaro);
        textoReintentarTitulo.alignment = TextAlignmentOptions.Center;
        alto(textoReintentarTitulo.gameObject, 34f);
        var sub = texto(col, "Desde el menú puedes volver a intentarlo.", fuenteNormal, 16f, textoSuave);
        sub.alignment = TextAlignmentOptions.Center;
        alto(sub.gameObject, 24f);
        botonAlMenu = botonMenu(col, "Volver al menú", reiniciar, true);
    }

    // ---------- Negociación ----------

    void construirNegociacion(Transform raiz)
    {
        var panel = crear("Negociacion", raiz);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, -20f);
        panel.sizeDelta = new Vector2(1260f, 640f);
        grupoNegociacion = panel.gameObject.AddComponent<CanvasGroup>();
        imagen(panel, redondo, fondoPanel);
        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(30, 30, 26, 26);
        v.spacing = 14f; v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;

        var titulo = texto(panel, "Ofertas", fuenteFuerte, 44f, textoClaro);
        titulo.alignment = TextAlignmentOptions.Center;
        alto(titulo.gameObject, 54f); ancho(titulo.gameObject, 1100f);
        avisoNegociacion = texto(panel, "Acepta una o haz una contraoferta", fuenteNormal, 18f, textoSuave);
        avisoNegociacion.alignment = TextAlignmentOptions.Center;
        alto(avisoNegociacion.gameObject, 24f); ancho(avisoNegociacion.gameObject, 1100f);

        var filaTarjetas = crear("Tarjetas", panel);
        var h = filaTarjetas.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 22f; h.childAlignment = TextAnchor.UpperCenter;
        h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
        alto(filaTarjetas.gameObject, 440f); ancho(filaTarjetas.gameObject, 1160f);
        for (int i = 0; i < 3; i++) tarjetas.Add(crearTarjeta(filaTarjetas));
        grupoNegociacion.alpha = 0f;
        grupoNegociacion.gameObject.SetActive(false);
    }

    Tarjeta crearTarjeta(Transform padre)
    {
        var t = new Tarjeta();
        var r = crear("Oferta", padre);
        ancho(r.gameObject, 360f); alto(r.gameObject, 440f);
        t.raiz = r.gameObject;
        imagen(r, redondo, fondoCampo);
        var borde = crear("Borde", r); estirar(borde);
        t.borde = imagen(borde, anillo, cian); t.borde.raycastTarget = false;
        borde.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(24, 24, 20, 20); v.spacing = 8f;
        v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

        // Cabecera: retrato y nombre
        var cab = fila(r, 14f, 92f);
        var marco = crear("Retrato", cab);
        ancho(marco.gameObject, 92f); alto(marco.gameObject, 92f);
        imagen(marco, Sprites.redondeado(24), fondoCampo);
        var foto = crear("Foto", marco); estirar(foto, 4f, 0f, 4f, 4f);
        t.retrato = foto.gameObject.AddComponent<Image>();
        t.retrato.preserveAspect = true; t.retrato.raycastTarget = false;
        t.nombre = texto(cab, "", fuenteFuerte, 22f, textoClaro);
        flexible(t.nombre.gameObject);

        // Vista de la oferta
        var vo = crear("VistaOferta", r);
        var vov = vo.gameObject.AddComponent<VerticalLayoutGroup>();
        vov.spacing = 6f; vov.childControlWidth = vov.childControlHeight = true; vov.childForceExpandWidth = true; vov.childForceExpandHeight = false;
        t.vistaOferta = vo.gameObject;
        t.monto = texto(vo, "", fuenteFuerte, 34f, textoClaro);
        t.monto.textWrappingMode = TextWrappingModes.NoWrap; t.monto.enableAutoSizing = true; t.monto.fontSizeMin = 20f; t.monto.fontSizeMax = 34f;
        alto(t.monto.gameObject, 44f);
        t.porcentaje = texto(vo, "", fuenteFuerte, 22f, cian);
        alto(t.porcentaje.gameObject, 28f);
        t.condiciones = texto(vo, "", fuenteNormal, 16f, textoSuave);
        t.condiciones.alignment = TextAlignmentOptions.TopLeft;
        t.condiciones.overflowMode = TextOverflowModes.Ellipsis;
        alto(t.condiciones.gameObject, 104f);
        var aceptar = boton(vo, "Aceptar", redondo, Color.white, () => aceptarOferta(t), 50f, 19f);
        pintar(aceptar.GetComponent<Image>(), rosa);
        var contra = boton(vo, "Contraofertar", anillo, textoClaro, () => abrirContra(t, true), 46f, 17f);

        // Vista de la contraoferta
        var vc = crear("VistaContra", r);
        var vcv = vc.gameObject.AddComponent<VerticalLayoutGroup>();
        vcv.spacing = 8f; vcv.childControlWidth = vcv.childControlHeight = true; vcv.childForceExpandWidth = true; vcv.childForceExpandHeight = false;
        t.vistaContra = vc.gameObject;
        var et = texto(vc, "TU CONTRAOFERTA", fuenteFuerte, 13f, textoSuave);
        et.characterSpacing = 6f; alto(et.gameObject, 18f);
        var f = fila(vc, 10f, 0f);
        t.campoMonto = campo(f, "Monto (MXN)", "1500000");
        t.campoPorcentaje = campo(f, "% empresa", "10");
        t.campoMonto.contentType = TMP_InputField.ContentType.IntegerNumber;
        t.campoPorcentaje.contentType = TMP_InputField.ContentType.DecimalNumber;
        t.campoMonto.transform.parent.GetComponent<LayoutElement>().flexibleWidth = 2f;
        t.campoMensaje = campo(vc, "Argumento (opcional)", "Por qué te conviene");
        var enviar = boton(vc, "Enviar  ▶", redondo, Color.white, () => enviarContra(t), 50f, 19f);
        pintar(enviar.GetComponent<Image>(), rosa);
        boton(vc, "Cancelar", anillo, textoClaro, () => abrirContra(t, false), 40f, 16f);
        t.vistaContra.SetActive(false);
        return t;
    }

    void llenarOfertas()
    {
        var ofertas = ronda.ultimaSesion != null ? ronda.ultimaSesion.ofertas : null;
        int n = ofertas != null ? ofertas.Length : 0;
        avisoNegociacion.text = n > 1 ? "Varios jueces quieren invertir: acepta una o haz una contraoferta" : "Acepta la oferta o haz una contraoferta";
        avisoNegociacion.color = textoSuave;
        for (int i = 0; i < tarjetas.Count; i++)
        {
            var t = tarjetas[i];
            t.raiz.SetActive(i < n);
            if (i >= n) continue;
            var o = ofertas[i];
            t.clave = o.clave;
            Juez j = ronda.juezPorClave(o.clave);
            string archivo = o.clave == "financial" ? "financiero" : o.clave == "technical" ? "tecnologico" : "mercado";
            t.retrato.sprite = Resources.Load<Sprite>("Retratos/" + archivo);
            t.nombre.text = j != null ? RondaManager.nombreJuez(j.especialidad) : o.juez;
            Color c = o.clave == "financial" ? new Color32(80, 210, 130, 255) : o.clave == "technical" ? new Color32(120, 160, 255, 255) : new Color32(255, 165, 70, 255);
            t.nombre.color = c;
            t.borde.color = new Color(c.r, c.g, c.b, 0.7f);
            t.monto.text = string.IsNullOrEmpty(o.monto) ? "—" : o.monto;
            t.porcentaje.text = string.IsNullOrEmpty(o.porcentaje) ? "" : "por el " + o.porcentaje;
            bool sinCond = string.IsNullOrWhiteSpace(o.condiciones) || Regex.IsMatch(o.condiciones.Trim(), @"(?i)^(none|ninguna|no conditions|sin condiciones|-)\.?$");
            t.condiciones.text = sinCond ? "Sin condiciones" : o.condiciones;
            t.campoMonto.text = montoNumero(o.monto);
            t.campoPorcentaje.text = Regex.Replace(o.porcentaje ?? "", @"[^\d.]", "");
            t.campoMensaje.text = "";
            abrirContra(t, false);
        }
    }

    void abrirContra(Tarjeta t, bool abrir)
    {
        // Solo una contraoferta abierta a la vez
        if (abrir) foreach (var otra in tarjetas) if (otra != t) abrirContra(otra, false);
        t.vistaOferta.SetActive(!abrir);
        t.vistaContra.SetActive(abrir);
        if (abrir && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(t.campoMonto.gameObject);
    }

    void aceptarOferta(Tarjeta t)
    {
        ronda.negociar(new PeticionNegociar { accion = "aceptar", clave = t.clave }, alNegociar);
        soltarFoco();
    }

    void enviarContra(Tarjeta t)
    {
        string monto = t.campoMonto.text.Trim(), parte = t.campoPorcentaje.text.Trim();
        if (monto.Length == 0 || parte.Length == 0)
        {
            avisoNegociacion.text = "Pon el monto y el porcentaje de tu contraoferta";
            avisoNegociacion.color = rosa;
            return;
        }
        ronda.negociar(new PeticionNegociar { accion = "contraoferta", clave = t.clave, monto = monto, porcentaje = parte, mensaje = t.campoMensaje.text.Trim() }, alNegociar);
        soltarFoco();
    }

    void alNegociar(bool ok, string respuesta)
    {
        if (ok) return;
        avisoNegociacion.text = "No se pudo enviar: " + respuesta;
        avisoNegociacion.color = rosa;
        negociacionVisibleAntes = true;   // no rellenar de nuevo: se queda lo que escribió
    }

    // "MXN 1,200,000" -> "1200000"; "MXN 1.2 millones" -> "1200000"
    static string montoNumero(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        string bajo = s.ToLowerInvariant();
        var m = Regex.Match(bajo, @"\d[\d.,]*");
        if (!m.Success) return "";
        if (bajo.Contains("mill") && double.TryParse(m.Value.Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            return ((long)(d * 1000000)).ToString(CultureInfo.InvariantCulture);
        return m.Value.Replace(",", "").Replace(".", "");
    }

    // ---------- Victoria ----------

    void construirVictoria(Transform raiz)
    {
        var tarjeta = crear("Victoria", raiz);
        tarjeta.anchorMin = tarjeta.anchorMax = tarjeta.pivot = new Vector2(0.5f, 1f);
        tarjeta.anchoredPosition = new Vector2(0f, -100f);
        tarjeta.sizeDelta = new Vector2(900f, 250f);
        grupoVictoria = tarjeta.gameObject.AddComponent<CanvasGroup>();
        var v = tarjeta.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6f; v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
        var titulo = texto(tarjeta, "¡GANASTE!", fuenteFuerte, 96f, Color.white);
        titulo.alignment = TextAlignmentOptions.Center;
        titulo.textWrappingMode = TextWrappingModes.NoWrap;
        titulo.enableVertexGradient = true;
        titulo.colorGradient = new VertexGradient(new Color32(255, 225, 90, 255), new Color32(255, 225, 90, 255), rosa, rosa);
        titulo.outlineWidth = 0.18f;
        titulo.outlineColor = new Color32(20, 10, 40, 255);
        alto(titulo.gameObject, 112f); ancho(titulo.gameObject, 900f);
        textoVictoriaTrato = texto(tarjeta, "", fuenteFuerte, 22f, textoSobreEscena);
        textoVictoriaTrato.alignment = TextAlignmentOptions.Center;
        textoVictoriaTrato.outlineWidth = 0.2f;
        textoVictoriaTrato.outlineColor = new Color32(10, 10, 25, 255);
        alto(textoVictoriaTrato.gameObject, 32f); ancho(textoVictoriaTrato.gameObject, 900f);
        botonVictoriaMenu = botonMenu(tarjeta, "Volver al menú", reiniciar, true);
        ancho(botonVictoriaMenu.gameObject, 320f);
        grupoVictoria.alpha = 0f;
        grupoVictoria.gameObject.SetActive(false);
    }

    // Botón redondo con un ícono. Si se apaga, el ícono se atenúa y lo cruza una raya.
    Button botonIcono(Transform padre, Sprite icono, UnityEngine.Events.UnityAction accion, bool principal, out Image imagenIcono, out Image imagenRaya)
    {
        var b = boton(padre, "", redondo, Color.white, accion, 48f, 15f);
        ancho(b.gameObject, 48f);
        pintar(b.GetComponent<Image>(), principal ? rosa : fondoCampo);
        var ic = crear("Icono", b.transform);
        estirar(ic, 12f, 12f, 12f, 12f);
        imagenIcono = imagen(ic, icono, principal ? Color.white : textoClaro);
        imagenIcono.raycastTarget = false;
        var ry = crear("Apagado", b.transform);
        estirar(ry, 9f, 9f, 9f, 9f);
        imagenRaya = imagen(ry, Iconos.raya(), rosa);
        imagenRaya.raycastTarget = false;
        imagenRaya.enabled = false;
        return b;
    }

    static void estadoIcono(Image icono, Image raya, bool encendido)
    {
        icono.color = encendido ? textoClaro : new Color(textoClaro.r, textoClaro.g, textoClaro.b, 0.35f);
        raya.enabled = !encendido;
    }

    // ---------- Menú de inicio y opciones ----------

    void irA(Vista v)
    {
        vista = v;
        seleccionar = true;
    }

    // Aparece/desaparece una pantalla con un fundido y un leve zoom.
    static void mostrar(CanvasGroup g, bool visible)
    {
        float a = Mathf.MoveTowards(g.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        g.alpha = a;
        g.interactable = g.blocksRaycasts = visible && a > 0.9f;
        bool activo = visible || a > 0.001f;
        if (g.gameObject.activeSelf != activo) g.gameObject.SetActive(activo);
        g.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, Mathf.SmoothStep(0f, 1f, a));
    }

    static void soltarFoco()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void partidaRapida()
    {
        usarEjemplo();
        iniciar();
    }

    void salir()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Oscurece los bordes de la escena detrás de los menús.
    void construirFondo(Transform raiz)
    {
        var r = crear("Fondo", raiz);
        estirar(r);
        grupoFondo = r.gameObject.AddComponent<CanvasGroup>();
        grupoFondo.blocksRaycasts = grupoFondo.interactable = false;
        imagen(r, Sprites.vineta(), Color.white).raycastTarget = false;
    }

    void construirMenu(Transform raiz)
    {
        var menu = crear("Menu", raiz);
        estirar(menu);
        grupoMenu = menu.gameObject.AddComponent<CanvasGroup>();

        var col = crear("Columna", menu);
        col.anchorMin = col.anchorMax = col.pivot = new Vector2(0.5f, 0.5f);
        col.sizeDelta = new Vector2(900f, 760f);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14f; v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;

        // Título (flota un poco)
        var caja = crear("Titulo", col);
        alto(caja.gameObject, 150f); ancho(caja.gameObject, 900f);
        var titulo = texto(caja, "TOKENS DE NEIL", fuenteFuerte, 118f, Color.white);
        estirar(titulo.rectTransform);
        titulo.alignment = TextAlignmentOptions.Center;
        titulo.textWrappingMode = TextWrappingModes.NoWrap;
        titulo.characterSpacing = 4f;
        titulo.enableVertexGradient = true;
        titulo.colorGradient = new VertexGradient(new Color32(120, 245, 255, 255), new Color32(120, 245, 255, 255), cian, rosa);
        tituloMenu = titulo.rectTransform;

        var sub = texto(col, "SHARK TANK  ·  JUDGE AGENT", fuenteFuerte, 30f, amarillo);
        sub.alignment = TextAlignmentOptions.Center;
        sub.characterSpacing = 18f;
        alto(sub.gameObject, 40f); ancho(sub.gameObject, 900f);

        var linea = crear("Linea", col);
        alto(linea.gameObject, 4f); ancho(linea.gameObject, 420f);
        imagen(linea, Sprites.degradado(rosa, cian), Color.white).raycastTarget = false;

        var espacio = crear("Espacio", col);
        alto(espacio.gameObject, 40f);

        botonJugar = botonMenu(col, "Jugar", () => irA(Vista.Idea), true);
        var opciones = botonMenu(col, "Opciones", () => irA(Vista.Opciones), false);
        var salirBoton = botonMenu(col, "Salir", salir, false);
        encadenar(botonJugar, opciones, salirBoton);

        var espacio2 = crear("Espacio", col);
        alto(espacio2.gameObject, 18f);

        // Estado de los agentes
        var chip = fila(col, 10f, 30f);
        chip.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        ancho(chip.gameObject, 900f);
        puntoMenu = punto(chip);
        textoConexionMenu = texto(chip, "Conectando con los agentes...", fuenteFuerte, 17f, textoSobreEscena);
        textoConexionMenu.textWrappingMode = TextWrappingModes.NoWrap;
        var ajuste = textoConexionMenu.gameObject.AddComponent<ContentSizeFitter>();
        ajuste.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Ayuda de controles, abajo
        var ayuda = texto(menu, "↑ ↓  elegir     ·     Enter  aceptar     ·     Esc  volver", fuenteNormal, 16f, textoSuave);
        ayuda.alignment = TextAlignmentOptions.Center;
        ayuda.rectTransform.anchorMin = new Vector2(0f, 0f); ayuda.rectTransform.anchorMax = new Vector2(1f, 0f);
        ayuda.rectTransform.pivot = new Vector2(0.5f, 0f);
        ayuda.rectTransform.sizeDelta = new Vector2(0f, 30f); ayuda.rectTransform.anchoredPosition = new Vector2(0f, 28f);
        var equipo = texto(menu, "Reto ENDAVA  ·  Tec de Monterrey", fuenteNormal, 14f, new Color(textoSuave.r, textoSuave.g, textoSuave.b, 0.6f));
        equipo.alignment = TextAlignmentOptions.Center;
        equipo.rectTransform.anchorMin = new Vector2(0f, 0f); equipo.rectTransform.anchorMax = new Vector2(1f, 0f);
        equipo.rectTransform.pivot = new Vector2(0.5f, 0f);
        equipo.rectTransform.sizeDelta = new Vector2(0f, 24f); equipo.rectTransform.anchoredPosition = new Vector2(0f, 6f);
    }

    void construirOpciones(Transform raiz)
    {
        var tarjeta = crear("Opciones", raiz);
        tarjeta.anchorMin = tarjeta.anchorMax = tarjeta.pivot = new Vector2(0.5f, 0.5f);
        tarjeta.sizeDelta = new Vector2(640f, 0f);
        grupoOpciones = tarjeta.gameObject.AddComponent<CanvasGroup>();
        imagen(tarjeta, redondo, fondoPanel);
        var borde = crear("Borde", tarjeta); estirar(borde);
        imagen(borde, anillo, new Color(cian.r, cian.g, cian.b, 0.35f)).raycastTarget = false;
        borde.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var v = tarjeta.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(40, 40, 34, 34); v.spacing = 14f;
        v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        tarjeta.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var titulo = texto(tarjeta, "Opciones", fuenteFuerte, 42f, textoClaro);
        alto(titulo.gameObject, 56f);
        textoVocesOp = filaOpcion(tarjeta, "Voces de los personajes", cambiarVoces);
        textoMusicaOp = filaOpcion(tarjeta, "Música", () => { if (musica != null) musica.alternar(); });
        textoCamaraOp = filaOpcion(tarjeta, "Cámara", () => { if (camara != null) camara.activa = !camara.activa; });

        // Avanzado: usar los agentes de Colab en vez de los de esta computadora
        var botonAvanzado = boton(tarjeta, "Opciones avanzadas", null, textoSuave, () => avanzado.SetActive(!avanzado.activeSelf), 34f, 15f);
        pintar(botonAvanzado.GetComponent<Image>(), new Color(0, 0, 0, 0));
        avanzado = crear("Avanzado", tarjeta).gameObject;
        var va = avanzado.AddComponent<VerticalLayoutGroup>();
        va.spacing = 8f; va.childControlWidth = va.childControlHeight = true; va.childForceExpandHeight = false;
        var botonColab = boton(avanzado.transform, "Usar agentes en Colab", anillo, textoClaro, cambiarColab, 40f, 16f);
        textoColab = botonColab.GetComponentInChildren<TextMeshProUGUI>();
        campoUrl = campo(avanzado.transform, "URL del Servicio (la imprime el paso 10 del notebook 4)", "https://...ngrok-free.dev");
        campoUrl.onValueChanged.AddListener(u => { if (usarColab) servicio.urlServicio = u; });
        campoUrl.transform.parent.gameObject.SetActive(false);
        avanzado.SetActive(false);

        botonVolverOpciones = botonMenu(tarjeta, "Volver", () => irA(Vista.Menu), true);
        botonVolverOpciones.GetComponent<LayoutElement>().minWidth = 0f;
    }

    void selectorIdioma(Transform padre)
    {
        var f = fila(padre, 10f, 40f);
        var et = texto(f, "IDIOMA DE LOS AGENTES", fuenteFuerte, 13f, textoSuave);
        et.characterSpacing = 6f;
        flexible(et.gameObject);
        var bEs = boton(f, "Español", pildora, textoClaro, () => elegirIdioma("es"), 38f, 16f);
        var bEn = boton(f, "English", pildora, textoClaro, () => elegirIdioma("en"), 38f, 16f);
        ancho(bEs.gameObject, 120f); ancho(bEn.gameObject, 120f);
        fondosEs.Add(bEs.GetComponent<Image>()); fondosEn.Add(bEn.GetComponent<Image>());
        letrasEs.Add(bEs.GetComponentInChildren<TextMeshProUGUI>()); letrasEn.Add(bEn.GetComponentInChildren<TextMeshProUGUI>());
    }

    TextMeshProUGUI filaOpcion(Transform padre, string etiqueta, UnityEngine.Events.UnityAction accion)
    {
        var f = fila(padre, 10f, 48f);
        var et = texto(f, etiqueta, fuenteNormal, 19f, textoClaro);
        flexible(et.gameObject);
        var b = boton(f, "", anillo, textoClaro, accion, 44f, 17f);
        ancho(b.gameObject, 160f);
        return b.GetComponentInChildren<TextMeshProUGUI>();
    }

    // Botón grande de menú, con foco visible para el teclado.
    Button botonMenu(Transform padre, string etiqueta, UnityEngine.Events.UnityAction accion, bool principal)
    {
        var b = boton(padre, etiqueta, redondo, principal ? Color.white : textoClaro, accion, 68f, 25f);
        ancho(b.gameObject, 460f);
        pintar(b.GetComponent<Image>(), principal ? rosa : fondoCampo);
        var c = b.colors;
        c.selectedColor = new Color(1.1f, 1.1f, 1.1f); c.disabledColor = new Color(0.5f, 0.5f, 0.6f, 0.55f);
        b.colors = c;
        var foco = crear("Foco", b.transform);
        estirar(foco, -5f, -5f, -5f, -5f);
        var img = imagen(foco, Sprites.anillo(18, 3f), cian);
        img.raycastTarget = false;
        var marca = texto(b.transform, "▶", fuenteFuerte, 20f, principal ? Color.white : cian);
        marca.rectTransform.anchorMin = marca.rectTransform.anchorMax = marca.rectTransform.pivot = new Vector2(0f, 0.5f);
        marca.rectTransform.sizeDelta = new Vector2(30f, 30f);
        marca.rectTransform.anchoredPosition = new Vector2(26f, 0f);
        var bm = b.gameObject.AddComponent<BotonMenu>();
        bm.foco = img; bm.marca = marca;
        return b;
    }

    // Arriba/abajo con el teclado recorre los botones en orden (y da la vuelta).
    static void encadenar(params Button[] botones)
    {
        for (int i = 0; i < botones.Length; i++)
        {
            var n = new Navigation { mode = Navigation.Mode.Explicit };
            n.selectOnUp = botones[(i + botones.Length - 1) % botones.Length];
            n.selectOnDown = botones[(i + 1) % botones.Length];
            botones[i].navigation = n;
        }
    }

    // ---------- Piezas ----------

    TMP_InputField campo(Transform padre, string etiqueta, string ayuda, bool obligatorio = false, int lineas = 1)
    {
        var caja = crear("Campo " + etiqueta, padre);
        var v = caja.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 6f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandHeight = false;
        flexible(caja.gameObject);
        // mismo ancho base para todos los campos: así las dos columnas de una fila quedan iguales
        var le = caja.GetComponent<LayoutElement>();
        le.preferredWidth = 10f; le.minWidth = 10f;

        var et = texto(caja, etiqueta.ToUpperInvariant() + (obligatorio ? "  <color=#EC4096>*</color>" : ""), fuenteFuerte, 13f, textoSuave);
        et.characterSpacing = 6f;
        alto(et.gameObject, 16f);

        var fondo = crear("Entrada", caja);
        float h = lineas == 1 ? 46f : 18f + lineas * 24f;
        alto(fondo.gameObject, h);
        var img = imagen(fondo, redondo, fondoCampo);
        var borde = crear("Borde", fondo); estirar(borde);
        var imgBorde = imagen(borde, anillo, bordeCampo); imgBorde.raycastTarget = false;

        var area = crear("Area", fondo);
        estirar(area, 14f, lineas == 1 ? 6f : 10f, 14f, lineas == 1 ? 6f : 10f);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = texto(area, ayuda, fuenteNormal, 17f, new Color(textoSuave.r, textoSuave.g, textoSuave.b, 0.55f));
        estirar(ph.rectTransform);
        ph.fontStyle = FontStyles.Italic;
        var tx = texto(area, "", fuenteNormal, 18f, textoClaro);
        estirar(tx.rectTransform);
        ph.alignment = tx.alignment = lineas == 1 ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.TopLeft;
        ph.textWrappingMode = TextWrappingModes.Normal;

        var input = fondo.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = tx;
        input.placeholder = ph;
        input.fontAsset = fuenteNormal;
        input.pointSize = 18f;
        input.targetGraphic = img;
        input.lineType = lineas == 1 ? TMP_InputField.LineType.SingleLine : TMP_InputField.LineType.MultiLineNewline;
        input.caretColor = cian;
        input.customCaretColor = true;
        input.caretWidth = 2;
        input.selectionColor = new Color(cian.r, cian.g, cian.b, 0.3f);
        var c = input.colors;
        c.normalColor = Color.white; c.highlightedColor = new Color(1.15f, 1.15f, 1.25f); c.selectedColor = Color.white; c.pressedColor = Color.white;
        input.colors = c;
        input.onSelect.AddListener(_ => imgBorde.color = cian);
        input.onDeselect.AddListener(_ => imgBorde.color = bordeCampo);
        return input;
    }

    Button boton(Transform padre, string etiqueta, Sprite sprite, Color colorTexto, UnityEngine.Events.UnityAction accion, float h, float tam)
    {
        var r = crear("Boton " + etiqueta, padre);
        alto(r.gameObject, h);
        var img = imagen(r, sprite != null ? sprite : redondo, sprite == anillo ? new Color(textoClaro.r, textoClaro.g, textoClaro.b, 0.5f) : Color.white);
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var c = b.colors;
        c.highlightedColor = new Color(1.12f, 1.12f, 1.12f); c.pressedColor = new Color(0.85f, 0.85f, 0.9f);
        b.colors = c;
        b.onClick.AddListener(accion);
        var t = texto(r, etiqueta, fuenteFuerte, tam, colorTexto);
        estirar(t.rectTransform, 12f, 0f, 12f, 0f);
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return b;
    }

    RectTransform fila(Transform padre, float espacio, float h)
    {
        var r = crear("Fila", padre);
        var hl = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = espacio; hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        if (h > 0f) alto(r.gameObject, h);
        return r;
    }

    Image punto(Transform padre)
    {
        var r = crear("Punto", padre);
        var le = r.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 12f; le.preferredHeight = le.minHeight = 12f;
        var img = imagen(r, Sprites.redondeado(6), amarillo);
        img.preserveAspect = true;
        return img;
    }

    TextMeshProUGUI texto(Transform padre, string t, TMP_FontAsset fuente, float tam, Color color)
    {
        var r = crear("Texto", padre);
        var tx = r.gameObject.AddComponent<TextMeshProUGUI>();
        tx.font = fuente; tx.fontSize = tam; tx.color = color; tx.text = t;
        tx.richText = true; tx.raycastTarget = false;
        tx.textWrappingMode = TextWrappingModes.Normal;
        tx.alignment = TextAlignmentOptions.MidlineLeft;
        return tx;
    }

    static RectTransform crear(string n, Transform padre)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    static Image imagen(RectTransform r, Sprite s, Color c)
    {
        var img = r.gameObject.AddComponent<Image>();
        img.sprite = s; img.color = c;
        pintar(img, c);
        img.type = s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        return img;
    }

    // Con los recuadros pixelados el color del relleno va dentro del sprite (así el borde claro no se oscurece).
    static void pintar(Image img, Color c)
    {
        if (Sprites.esMarco(img.sprite) && c.a > 0.01f) { img.sprite = Sprites.marcoDe(c); img.color = Color.white; }
        else img.color = c;
    }

    static void estirar(RectTransform r, float izq = 0f, float abajo = 0f, float der = 0f, float arriba = 0f)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(izq, abajo); r.offsetMax = new Vector2(-der, -arriba);
    }

    static void alto(GameObject g, float h)
    {
        var le = g.GetComponent<LayoutElement>();
        if (le == null) le = g.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = h;
    }

    static void ancho(GameObject g, float w)
    {
        var le = g.GetComponent<LayoutElement>();
        if (le == null) le = g.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
    }

    static void flexible(GameObject g, float alto = 0f)
    {
        var le = g.GetComponent<LayoutElement>();
        if (le == null) le = g.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        if (alto > 0f) le.flexibleHeight = alto;
    }

    // Sprites generados por código (bordes suaves, se estiran sin deformarse).
    static class Sprites
    {
        public static Sprite redondeado(int radio) => crear(radio, -1f);
        public static Sprite anillo(int radio, float grosor) => crear(radio, grosor);

        static Sprite crear(int radio, float grosor)
        {
            int tam = radio * 2 + 4;
            var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < tam; y++)
                for (int x = 0; x < tam; x++)
                {
                    float d = dentro(x + 0.5f, y + 0.5f, tam, radio);
                    float a = Mathf.Clamp01(d + 0.5f);
                    if (grosor > 0f) a *= Mathf.Clamp01(grosor - d + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            float b = radio + 2;
            return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // Distancia hacia dentro desde el borde de un rectángulo redondeado (negativa = fuera).
        static float dentro(float x, float y, int tam, int radio)
        {
            float m = 1f;   // margen para el antialias
            float cx = Mathf.Clamp(x, radio + m, tam - radio - m);
            float cy = Mathf.Clamp(y, radio + m, tam - radio - m);
            float dx = x - cx, dy = y - cy;
            if (dx != 0f || dy != 0f) return radio - Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Min(Mathf.Min(x - m, tam - m - x), Mathf.Min(y - m, tam - m - y));
        }

        // Oscuro en los bordes y un poco menos al centro, para que el menú resalte sobre la escena.
        public static Sprite vineta()
        {
            const int w = 128, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 0.85f + v * v);
                    float a = Mathf.Lerp(0.5f, 0.92f, Mathf.SmoothStep(0.15f, 1.35f, d));
                    tex.SetPixel(x, y, new Color(0.02f, 0.02f, 0.07f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // Recuadro pixelado como la caja de diálogo: borde oscuro, línea blanca, línea azul y relleno blanco.
        // relleno = false: solo el marco (para bordes encima de otro recuadro).
        public static Sprite marco(bool relleno) => relleno ? marcoDe(Color.white) : crearMarco(Color.clear);

        static readonly Dictionary<Color32, Sprite> marcos = new Dictionary<Color32, Sprite>();
        public static bool esMarco(Sprite s) => s != null && marcos.ContainsValue(s);

        // Recuadro relleno de un color, con el borde claro y la línea azul de siempre.
        public static Sprite marcoDe(Color relleno)
        {
            Color32 k = relleno;
            if (!marcos.TryGetValue(k, out var sp)) { sp = crearMarco(relleno); marcos[k] = sp; }
            return sp;
        }

        static Sprite crearMarco(Color relleno)
        {
            const int tam = 48, radio = 10, borde = 16;
            var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color claro = new Color32(222, 228, 248, 255), hueco = new Color32(14, 16, 30, 255), azul = new Color32(88, 120, 200, 255);
            for (int y = 0; y < tam; y++)
                for (int x = 0; x < tam; x++)
                {
                    float d = dentro(x + 0.5f, y + 0.5f, tam, radio);
                    Color c = d < 0f ? Color.clear : d < 3.5f ? claro : d < 6f ? hueco : d < 8.5f ? azul : relleno;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(borde, borde, borde, borde));
        }

        public static Sprite degradado(Color a, Color b)
        {
            var tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) tex.SetPixel(x, 0, Color.Lerp(a, b, x / 63f));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
