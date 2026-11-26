using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Interfaz del usuario (uGUI, hecha por código):
//  - Antes de la sesión: formulario de la idea (7 campos + pitch opcional), letrero de conexión
//    y botones Iniciar sesión / Usar ejemplo. La pantalla grande muestra lo que se va escribiendo.
//  - Durante y después: una barra arriba con la conexión, la ronda, las voces y Reiniciar.
public class FormularioIdea : MonoBehaviour
{
    public IdeaNegocio idea = new IdeaNegocio();

    // Colores (combinan con los neones de la escena)
    static readonly Color fondoPanel = new Color32(12, 14, 28, 250);
    static readonly Color fondoCampo = new Color32(24, 28, 52, 255);
    static readonly Color bordeCampo = new Color32(62, 72, 118, 255);
    static readonly Color cian = new Color32(0, 214, 230, 255);
    static readonly Color rosa = new Color32(236, 64, 150, 255);
    static readonly Color textoClaro = new Color32(240, 242, 255, 255);
    static readonly Color textoSuave = new Color32(150, 162, 205, 255);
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
    TextMeshProUGUI textoConexion, textoUrlNgrok, aviso, textoBarra, textoConexionBarra, textoVoces, textoBotonReiniciar, textoColab, textoCamara;
    CamaraCinematica camara;
    MusicaFondo musica;
    TextMeshProUGUI textoMusica;
    Image puntoConexion, puntoBarra;
    Button botonIniciar;
    GameObject avanzado;
    bool enviando, usarColab;
    string idioma = "es";
    Image botonEs, botonEn;
    TextMeshProUGUI textoEs, textoEn;
    float mostrarFormulario = 1f;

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
        redondo = Sprites.redondeado(14);
        anillo = Sprites.anillo(14, 2f);
        pildora = Sprites.redondeado(24);
        asegurarEventSystem();
        construir();
    }

    // ---------- Lógica ----------

    void Update()
    {
        bool sinSesion = ronda.ultimaSesion == null && !servicio.enSesion && !enviando;
        mostrarFormulario = Mathf.MoveTowards(mostrarFormulario, sinSesion ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        float t = Mathf.SmoothStep(0f, 1f, mostrarFormulario);
        grupoFormulario.alpha = t;
        grupoFormulario.interactable = grupoFormulario.blocksRaycasts = t > 0.95f;
        panel.anchoredPosition = new Vector2(Mathf.Lerp(-700f, 32f, t), 0f);
        grupoBarra.alpha = 1f - t;
        grupoBarra.interactable = grupoBarra.blocksRaycasts = t < 0.05f;

        actualizarConexion();
        botonIniciar.interactable = servicio.conectado && sinSesion && !string.IsNullOrWhiteSpace(campoNombre.text);

        // Barra durante la sesión
        if (ronda.terminada && ronda.ultimaSesion != null)
        {
            string r = ronda.ultimaSesion.resultado == "gana" ? "<color=#46DC78>GANA</color>"
                     : ronda.ultimaSesion.resultado == "pierde" ? "<color=#FF5A5A>PIERDE</color>" : "SIN DECISIÓN";
            textoBarra.text = "Ronda " + ronda.ronda + "  ·  Resultado: " + r;
            textoBotonReiniciar.text = "Nueva idea";
        }
        else
        {
            textoBarra.text = "Ronda " + Mathf.Max(1, ronda.ronda) + "  ·  <color=#96A2CD>Espacio, Enter o clic en la caja para avanzar</color>";
            textoBotonReiniciar.text = "Reiniciar";
        }
        textoVoces.text = dialogo != null && dialogo.vozActiva != null && dialogo.vozActiva.activa ? "Voces: sí" : "Voces: no";
        textoCamara.text = camara != null && camara.activa ? "Cámara: cine" : "Cámara: fija";
        textoMusica.text = musica != null && musica.disponible && musica.activa ? "Música: sí" : "Música: no";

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
        textoConexion.text = textoConexionBarra.text = texto;
        puntoConexion.color = puntoBarra.color = color;
        textoUrlNgrok.text = url;
        textoUrlNgrok.gameObject.SetActive(!string.IsNullOrEmpty(url));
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
        ronda.iniciarSesion(new PeticionIniciar { usar_idea_por_defecto = false, idea = idea, idioma = idioma }, (ok, respuesta) =>
        {
            enviando = false;
            if (!ok) aviso.text = "No se pudo iniciar: " + respuesta;
        });
    }

    void reiniciar()
    {
        enviando = true;
        ronda.reiniciar((ok, respuesta) =>
        {
            enviando = false;
            aviso.text = ok ? "" : "No se pudo reiniciar en el Servicio: " + respuesta;
            alCambiar();   // la pantalla vuelve a mostrar lo que hay en el formulario
        });
    }

    // Idea de prueba del documento del reto (EcoTrack).
    void usarEjemplo()
    {
        campoNombre.text = "EcoTrack";
        campoDescripcion.text = "Sistema de energía para casas que usa IA para optimizar el consumo.";
        campoMercado.text = "Dueños de casa y pequeños negocios que cuidan el ambiente";
        campoIngresos.text = "Venta del dispositivo y suscripción mensual";
        campoTraccion.text = "500 usuarios beta y 50,000 dólares en preventas";
        campoInversion.text = "300,000 dólares por el 10% de la empresa";
        campoFondos.text = "";
        campoPitch.text = "";
        alCambiar();
    }

    void elegirIdioma(string nuevo)
    {
        idioma = nuevo == "en" ? "en" : "es";
        PlayerPrefs.SetString("IdiomaAgentes", idioma);
        botonEs.color = idioma == "es" ? cian : fondoCampo;
        botonEn.color = idioma == "en" ? cian : fondoCampo;
        textoEs.color = idioma == "es" ? fondoPanel : textoSuave;
        textoEn.color = idioma == "en" ? fondoPanel : textoSuave;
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

        construirFormulario(raiz.transform);
        construirBarra(raiz.transform);
    }

    void construirFormulario(Transform raiz)
    {
        panel = crear("Formulario", raiz);
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(0f, 1f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.sizeDelta = new Vector2(640f, -64f);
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

        // Letrero de conexión
        var chip = fila(col, 10f, 34f);
        puntoConexion = punto(chip);
        textoConexion = texto(chip, "Conectando con los agentes...", fuenteFuerte, 17f, textoClaro);
        flexible(textoConexion.gameObject);
        textoUrlNgrok = texto(col, "", fuenteNormal, 14f, textoSuave);
        alto(textoUrlNgrok.gameObject, 18f);

        var titulo = texto(col, "Presenta tu idea", fuenteFuerte, 42f, textoClaro);
        alto(titulo.gameObject, 54f);
        var sub = texto(col, "Lo que escribas aparece en la pantalla del estudio. Los jueces lo leen antes de tu pitch.", fuenteNormal, 17f, textoSuave);
        alto(sub.gameObject, 46f);

        // Idioma en que hablan los agentes
        var filaIdioma = fila(col, 10f, 40f);
        var etIdioma = texto(filaIdioma, "IDIOMA DE LOS AGENTES", fuenteFuerte, 13f, textoSuave);
        etIdioma.characterSpacing = 6f;
        flexible(etIdioma.gameObject);
        var bEs = boton(filaIdioma, "Español", pildora, textoClaro, () => elegirIdioma("es"), 38f, 16f);
        var bEn = boton(filaIdioma, "English", pildora, textoClaro, () => elegirIdioma("en"), 38f, 16f);
        ancho(bEs.gameObject, 120f); ancho(bEn.gameObject, 120f);
        botonEs = bEs.GetComponent<Image>(); botonEn = bEn.GetComponent<Image>();
        textoEs = bEs.GetComponentInChildren<TextMeshProUGUI>(); textoEn = bEn.GetComponentInChildren<TextMeshProUGUI>();
        elegirIdioma(PlayerPrefs.GetString("IdiomaAgentes", "es"));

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

        campoNombre = campo(contenido, "Nombre del negocio", "Ej. EcoTrack", true);
        campoDescripcion = campo(contenido, "Descripción", "Qué es y qué problema resuelve", true, 3);
        var f1 = fila(contenido, 14f, 0f);
        campoMercado = campo(f1, "Mercado objetivo", "A quién le vendes");
        campoIngresos = campo(f1, "Modelo de ingresos", "Cómo ganas dinero");
        var f2 = fila(contenido, 14f, 0f);
        campoTraccion = campo(f2, "Tracción actual", "Usuarios, ventas, pilotos...");
        campoInversion = campo(f2, "Inversión solicitada", "Cuánto y por qué %");
        campoFondos = campo(contenido, "Uso de los fondos", "En qué vas a usar el dinero");
        campoPitch = campo(contenido, "Tu pitch (opcional)", "Lo que le dirías a los jueces al entrar. Si lo dejas vacío, el emprendedor lo escribe con los datos de arriba.", false, 5);
        orden = new[] { campoNombre, campoDescripcion, campoMercado, campoIngresos, campoTraccion, campoInversion, campoFondos, campoPitch };
        foreach (var c in orden) c.onValueChanged.AddListener(_ => alCambiar());

        // Opciones avanzadas (Colab)
        var botonAvanzado = boton(contenido, "Opciones avanzadas", null, textoSuave, () => avanzado.SetActive(!avanzado.activeSelf), 34f, 15f);
        botonAvanzado.GetComponent<Image>().color = new Color(0, 0, 0, 0);
        avanzado = crear("Avanzado", contenido).gameObject;
        var va = avanzado.AddComponent<VerticalLayoutGroup>();
        va.spacing = 8f; va.childControlWidth = va.childControlHeight = true; va.childForceExpandHeight = false;
        var botonColab = boton(avanzado.transform, "Usar agentes en Colab", anillo, textoClaro, cambiarColab, 40f, 16f);
        textoColab = botonColab.GetComponentInChildren<TextMeshProUGUI>();
        campoUrl = campo(avanzado.transform, "URL del Servicio (la imprime el paso 10 del notebook 4)", "https://...ngrok-free.dev");
        campoUrl.onValueChanged.AddListener(u => { if (usarColab) servicio.urlServicio = u; });
        campoUrl.transform.parent.gameObject.SetActive(false);
        avanzado.SetActive(false);

        // Aviso y botones
        aviso = texto(col, "", fuenteFuerte, 16f, rosa);
        alto(aviso.gameObject, 22f);
        var botones = fila(col, 14f, 58f);
        var ejemplo = boton(botones, "Usar ejemplo", anillo, textoClaro, usarEjemplo, 58f, 19f);
        ancho(ejemplo.gameObject, 200f);
        botonIniciar = boton(botones, "Iniciar sesión  ▶", redondo, Color.white, iniciar, 58f, 21f);
        botonIniciar.GetComponent<Image>().color = rosa;
        var colores = botonIniciar.colors;
        colores.disabledColor = new Color(0.45f, 0.45f, 0.55f, 0.6f);
        botonIniciar.colors = colores;
        flexible(botonIniciar.gameObject);
    }

    void construirBarra(Transform raiz)
    {
        var barra = crear("Barra", raiz);
        barra.anchorMin = barra.anchorMax = barra.pivot = new Vector2(0f, 1f);
        barra.anchoredPosition = new Vector2(24f, -20f);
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
        var voces = boton(barra, "Voces: sí", anillo, textoClaro, cambiarVoces, 44f, 15f);
        ancho(voces.gameObject, 120f);
        textoVoces = voces.GetComponentInChildren<TextMeshProUGUI>();
        var camaraBoton = boton(barra, "Cámara: cine", anillo, textoClaro, () => { if (camara != null) camara.activa = !camara.activa; }, 44f, 15f);
        ancho(camaraBoton.gameObject, 150f);
        textoCamara = camaraBoton.GetComponentInChildren<TextMeshProUGUI>();
        var musicaBoton = boton(barra, "Música: sí", anillo, textoClaro, () => { if (musica != null) musica.alternar(); }, 44f, 15f);
        ancho(musicaBoton.gameObject, 130f);
        textoMusica = musicaBoton.GetComponentInChildren<TextMeshProUGUI>();
        var reiniciarBoton = boton(barra, "Reiniciar", redondo, Color.white, reiniciar, 44f, 16f);
        reiniciarBoton.GetComponent<Image>().color = rosa;
        ancho(reiniciarBoton.gameObject, 150f);
        textoBotonReiniciar = reiniciarBoton.GetComponentInChildren<TextMeshProUGUI>();
        grupoBarra.alpha = 0f;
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
        img.type = s != null && s.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        return img;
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

        public static Sprite degradado(Color a, Color b)
        {
            var tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) tex.SetPixel(x, 0, Color.Lerp(a, b, x / 63f));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
