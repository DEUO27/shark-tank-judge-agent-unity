using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Caja de diálogo estilo novela visual / Pokémon: el personaje que habla aparece de frente
// y abajo su caja con el texto letra por letra. Si el texto no cabe se parte en páginas.
// Se avanza con Espacio, Enter o clic en la caja.
// Cuando un juez pregunta, la caja se queda con su pregunta y abajo aparece una línea para contestar
// (Enter o ▶ envía; IA escribe una respuesta sugerida en la casilla, que el usuario puede cambiar y enviar).
public class DialogoNovela : MonoBehaviour
{
    public float letrasPorSegundo = 45f;
    public int tamanoTexto = 34;
    public Color colorTexto = new Color32(56, 56, 72, 255);
    public Color colorSombra = new Color32(208, 208, 216, 255);
    public Color colorBorde = new Color32(40, 44, 62, 255);
    public Color colorAcento = new Color32(88, 120, 200, 255);

    // true mientras hay un mensaje en pantalla que el usuario no ha terminado de leer
    public bool ocupado { get; private set; }
    public bool visible => raiz != null && raiz.activeSelf;
    // true mientras la caja espera que el usuario conteste una pregunta
    public bool pidiendo { get; private set; }

    GameObject raiz;
    RectTransform caja, etiqueta, retratoRect;
    Image retrato;
    TextMeshProUGUI texto, sombra, nombre;
    RectTransform flecha;
    TextMeshProUGUI puntos;

    Action alTerminar;
    VozAnimalese voz;
    VozAnimalese.Perfil perfilVoz;
    public VozAnimalese vozActiva => voz;
    int pagina, paginas, visibles, ultimo;
    float acumulado, tiempoAnimacion;
    bool paginaCompleta, esperando, derecha, forzarAvance;
    Vector2 posRetrato;

    RectTransform filaRespuesta;
    TMP_InputField campo;
    TextMeshProUGUI ayudaCampo;
    Button botonIA, botonEnviar;
    bool pensandoIA;
    Action<string> alResponder;
    Action alPedirAyuda;
    const float altoCaja = 250f, altoCajaRespuesta = 344f;
    static readonly Color rosa = new Color32(236, 64, 150, 255);

    const float anchoReferencia = 1920f;

    void Awake()
    {
        construir();
        voz = GetComponent<VozAnimalese>();
        if (voz == null) voz = gameObject.AddComponent<VozAnimalese>();
        raiz.SetActive(false);
    }

    // Muestra un mensaje. alTerminar se llama cuando el usuario pasa la última página.
    public void mostrar(string quien, Sprite imagen, bool aLaDerecha, Color colorNombre, string mensaje, Action terminado,
                        VozAnimalese.Perfil perfil = null)
    {
        cerrarRespuesta();
        perfilVoz = perfil;
        voz.reiniciar();
        raiz.SetActive(true);
        esperando = false;
        puntos.gameObject.SetActive(false);
        bool mismoPersonaje = retrato.sprite == imagen && derecha == aLaDerecha && retrato.enabled;
        derecha = aLaDerecha;
        retrato.sprite = imagen;
        retrato.enabled = imagen != null;
        posRetrato = new Vector2(aLaDerecha ? anchoReferencia - 330f : 330f, 150f);
        retratoRect.anchoredPosition = mismoPersonaje ? posRetrato : posRetrato + new Vector2(aLaDerecha ? 120f : -120f, 0f);
        if (!mismoPersonaje) tiempoAnimacion = 0f;

        etiqueta.anchorMin = etiqueta.anchorMax = etiqueta.pivot = new Vector2(aLaDerecha ? 1f : 0f, 1f);
        etiqueta.anchoredPosition = new Vector2(aLaDerecha ? -50f : 50f, 52f);
        nombre.text = quien;
        nombre.color = colorNombre;
        etiqueta.sizeDelta = new Vector2(Mathf.Max(260f, nombre.GetPreferredValues(quien).x + 70f), 64f);

        texto.text = sombra.text = mensaje;
        texto.pageToDisplay = sombra.pageToDisplay = 1;
        texto.maxVisibleCharacters = sombra.maxVisibleCharacters = 0;
        texto.ForceMeshUpdate();
        paginas = Mathf.Max(1, texto.textInfo.pageCount);
        alTerminar = terminado;
        ocupado = true;
        abrirPagina(1);
    }

    // Deja la caja con "..." mientras llega el siguiente mensaje.
    public void esperar()
    {
        if (!raiz.activeSelf) return;
        esperando = true;
        flecha.gameObject.SetActive(false);
        puntos.gameObject.SetActive(true);
    }

    // Igual que presionar Espacio (para un botón de "siguiente" o para pruebas).
    public void avanzarAhora() { forzarAvance = true; }

    public void ocultar()
    {
        cerrarRespuesta();
        ocupado = false;
        esperando = false;
        alTerminar = null;
        if (raiz != null) raiz.SetActive(false);
    }

    // Deja la pregunta en la caja y abajo una línea para contestar.
    public void pedirRespuesta(string quien, Sprite imagen, bool aLaDerecha, Color colorNombre, string pregunta,
                               Action<string> responder, Action ayuda)
    {
        if (!(visible && nombre.text == quien && texto.text == pregunta))
            mostrar(quien, imagen, aLaDerecha, colorNombre, pregunta, null, null);
        ocupado = false;
        esperando = false;
        puntos.gameObject.SetActive(false);
        flecha.gameObject.SetActive(false);
        pidiendo = true;
        alResponder = responder;
        alPedirAyuda = ayuda;
        caja.sizeDelta = new Vector2(caja.sizeDelta.x, altoCajaRespuesta);
        ajustarTexto(true);
        filaRespuesta.gameObject.SetActive(true);
        campo.text = "";
        ponerPensando(false);
        enfocar();
    }

    // Respuesta sugerida por el agente: va a la casilla y el usuario decide si la cambia y la envía.
    public void ponerSugerencia(string sugerencia)
    {
        if (!pidiendo) return;
        ponerPensando(false);
        if (!string.IsNullOrWhiteSpace(sugerencia)) campo.text = sugerencia.Trim();
        enfocar();
        campo.MoveTextEnd(false);
    }

    void ponerPensando(bool si)
    {
        pensandoIA = si;
        campo.interactable = !si;
        botonIA.interactable = botonEnviar.interactable = !si;
        ayudaCampo.text = si ? "La IA está escribiendo una respuesta..." : "Escribe tu respuesta...";
        if (si) campo.text = "";
    }

    void enfocar()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(campo.gameObject);
        campo.ActivateInputField();
    }

    void cerrarRespuesta()
    {
        if (!pidiendo) return;
        pidiendo = false;
        alResponder = null;
        alPedirAyuda = null;
        filaRespuesta.gameObject.SetActive(false);
        caja.sizeDelta = new Vector2(caja.sizeDelta.x, altoCaja);
        ajustarTexto(false);
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == campo.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
    }

    // En modo respuesta el texto deja sitio abajo para la línea y se achica si no cabe.
    void ajustarTexto(bool respuesta)
    {
        foreach (var t in new[] { texto, sombra })
        {
            float d = t == sombra ? 3f : 0f;
            var r = (RectTransform)t.transform;
            r.offsetMin = new Vector2(54f + d, (respuesta ? 180f : 40f) - d);
            r.offsetMax = new Vector2(-84f + d, -38f - d);
            t.enableAutoSizing = respuesta;
            t.fontSizeMin = 22f;
            t.fontSizeMax = tamanoTexto;
            if (!respuesta) t.fontSize = tamanoTexto;
            t.overflowMode = respuesta ? TextOverflowModes.Ellipsis : TextOverflowModes.Page;
            if (respuesta) { t.pageToDisplay = 1; t.maxVisibleCharacters = 99999; }
        }
    }

    void enviarRespuesta()
    {
        if (!pidiendo || pensandoIA) return;
        string t = campo.text.Trim();
        if (t.Length == 0) { campo.ActivateInputField(); return; }
        var r = alResponder;
        cerrarRespuesta();
        esperar();
        r?.Invoke(t);
    }

    // IA: no envía nada, solo pide una respuesta sugerida para la casilla.
    void pedirAyuda()
    {
        if (!pidiendo || pensandoIA) return;
        ponerPensando(true);
        alPedirAyuda?.Invoke();
    }

    void abrirPagina(int p)
    {
        pagina = p;
        texto.pageToDisplay = sombra.pageToDisplay = p;
        var info = texto.textInfo.pageInfo[Mathf.Clamp(p - 1, 0, texto.textInfo.pageInfo.Length - 1)];
        visibles = info.firstCharacterIndex;
        ultimo = info.lastCharacterIndex + 1;
        acumulado = 0f;
        paginaCompleta = false;
        flecha.gameObject.SetActive(false);
        aplicarVisibles();
    }

    void aplicarVisibles()
    {
        texto.maxVisibleCharacters = sombra.maxVisibleCharacters = visibles;
    }

    void Update()
    {
        if (!raiz.activeSelf) return;

        // Animación de entrada del retrato
        if (tiempoAnimacion < 1f)
        {
            tiempoAnimacion = Mathf.Min(1f, tiempoAnimacion + Time.unscaledDeltaTime / 0.18f);
            float t = 1f - Mathf.Pow(1f - tiempoAnimacion, 3f);
            retratoRect.anchoredPosition = Vector2.Lerp(retratoRect.anchoredPosition, posRetrato, t);
            retrato.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.3f, 1f, t));
        }

        if (esperando)
        {
            puntos.text = new string('.', 1 + (int)(Time.unscaledTime * 2.5f) % 3);
            return;
        }
        if (!ocupado) return;

        // Letra por letra
        if (!paginaCompleta)
        {
            acumulado += Time.unscaledDeltaTime * letrasPorSegundo;
            int n = (int)acumulado;
            if (n > 0)
            {
                acumulado -= n;
                int antes = visibles;
                visibles = Mathf.Min(ultimo, visibles + n);
                aplicarVisibles();
                // una sílaba de voz por las letras nuevas
                var info = texto.textInfo.characterInfo;
                for (int i = antes; i < visibles && i < texto.textInfo.characterCount; i++)
                    voz.letra(info[i].character, perfilVoz);
            }
            if (visibles >= ultimo) completarPagina();
        }
        else
        {
            flecha.anchoredPosition = new Vector2(-46f, 30f + Mathf.Sin(Time.unscaledTime * 7f) * 4f);
        }

        if (avanzar())
        {
            if (!paginaCompleta)
            {
                visibles = ultimo;
                aplicarVisibles();
                completarPagina();
            }
            else if (pagina < paginas) abrirPagina(pagina + 1);
            else
            {
                ocupado = false;
                flecha.gameObject.SetActive(false);
                var fin = alTerminar;
                alTerminar = null;
                fin?.Invoke();
            }
        }
    }

    void completarPagina()
    {
        paginaCompleta = true;
        flecha.gameObject.SetActive(true);
    }

    bool avanzar()
    {
        if (forzarAvance) { forzarAvance = false; return true; }
        var teclado = Keyboard.current;
        if (teclado != null && (teclado.spaceKey.wasPressedThisFrame || teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame))
            return true;
        var mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame &&
               RectTransformUtility.RectangleContainsScreenPoint(caja, mouse.position.ReadValue(), null);
    }

    // ---------- Construcción de la interfaz (todo por código) ----------

    void construir()
    {
        raiz = new GameObject("DialogoNovela", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        raiz.transform.SetParent(transform, false);
        var canvas = raiz.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = raiz.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(anchoReferencia, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Sprite marco = crearMarco();
        TMP_FontAsset fuente = TMP_Settings.defaultFontAsset;

        // Retrato (detrás de la caja, así la caja le tapa los pies)
        retratoRect = crear("Retrato", raiz.transform);
        retratoRect.anchorMin = retratoRect.anchorMax = Vector2.zero;
        retratoRect.pivot = new Vector2(0.5f, 0f);
        retratoRect.sizeDelta = new Vector2(560f, 560f);
        retrato = retratoRect.gameObject.AddComponent<Image>();
        retrato.preserveAspect = true;
        retrato.raycastTarget = false;

        // Caja
        caja = crear("Caja", raiz.transform);
        caja.anchorMin = new Vector2(0f, 0f);
        caja.anchorMax = new Vector2(1f, 0f);
        caja.pivot = new Vector2(0.5f, 0f);
        caja.sizeDelta = new Vector2(-120f, 250f);
        caja.anchoredPosition = new Vector2(0f, 28f);
        var fondo = caja.gameObject.AddComponent<Image>();
        fondo.sprite = marco;
        fondo.type = Image.Type.Sliced;
        fondo.pixelsPerUnitMultiplier = 0.5f;

        sombra = crearTexto("Sombra", caja, fuente, colorSombra);
        ((RectTransform)sombra.transform).offsetMin += new Vector2(3f, -3f);
        ((RectTransform)sombra.transform).offsetMax += new Vector2(3f, -3f);
        texto = crearTexto("Texto", caja, fuente, colorTexto);

        // Flecha ▼ que parpadea cuando se puede avanzar
        flecha = crear("Flecha", caja);
        flecha.anchorMin = flecha.anchorMax = new Vector2(1f, 0f);
        flecha.pivot = new Vector2(0.5f, 0.5f);
        flecha.sizeDelta = new Vector2(30f, 22f);
        var imgFlecha = flecha.gameObject.AddComponent<Image>();
        imgFlecha.sprite = crearFlecha();
        imgFlecha.color = new Color32(220, 64, 64, 255);
        imgFlecha.raycastTarget = false;
        flecha.gameObject.SetActive(false);

        // "..." mientras los agentes piensan
        puntos = crearTexto("Pensando", caja, fuente, colorAcento);
        var rp = (RectTransform)puntos.transform;
        rp.anchorMin = rp.anchorMax = new Vector2(1f, 0f);
        rp.pivot = new Vector2(1f, 0f);
        rp.sizeDelta = new Vector2(120f, 60f);
        rp.anchoredPosition = new Vector2(-40f, 18f);
        puntos.overflowMode = TextOverflowModes.Overflow;
        puntos.alignment = TextAlignmentOptions.BottomRight;
        puntos.fontSize = 48;
        puntos.gameObject.SetActive(false);

        construirRespuesta(fuente);

        // Etiqueta con el nombre
        etiqueta = crear("Nombre", caja);
        etiqueta.sizeDelta = new Vector2(320f, 64f);
        var fondoNombre = etiqueta.gameObject.AddComponent<Image>();
        fondoNombre.sprite = marco;
        fondoNombre.type = Image.Type.Sliced;
        fondoNombre.pixelsPerUnitMultiplier = 0.5f;
        nombre = crearTexto("Texto", etiqueta, fuente, colorTexto);
        var rn = (RectTransform)nombre.transform;
        rn.offsetMin = new Vector2(26f, 6f);
        rn.offsetMax = new Vector2(-26f, -6f);
        nombre.fontSize = 30;
        nombre.fontStyle = FontStyles.Bold;
        nombre.alignment = TextAlignmentOptions.Center;
        nombre.overflowMode = TextOverflowModes.Overflow;
        nombre.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // Línea para contestar: campo de texto, botón IA y botón ▶ (con el mismo estilo pixelado de la caja).
    void construirRespuesta(TMP_FontAsset fuente)
    {
        const float alto = 84f, altoCampo = 128f, hueco = 12f;   // la casilla cabe 3 líneas; los botones son cuadrados
        filaRespuesta = crear("Respuesta", caja);
        filaRespuesta.anchorMin = new Vector2(0f, 0f);
        filaRespuesta.anchorMax = new Vector2(1f, 0f);
        filaRespuesta.pivot = new Vector2(0.5f, 0f);
        filaRespuesta.offsetMin = new Vector2(46f, 34f);
        filaRespuesta.offsetMax = new Vector2(-46f, 34f + altoCampo);

        // Campo
        var fondo = crear("Campo", filaRespuesta);
        fondo.anchorMin = Vector2.zero; fondo.anchorMax = Vector2.one;
        fondo.offsetMin = Vector2.zero; fondo.offsetMax = new Vector2(-(alto + hueco) * 2f, 0f);
        var img = fondo.gameObject.AddComponent<Image>();
        img.sprite = crearCampo();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.5f;
        var area = crear("Area", fondo);
        area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(22f, 12f); area.offsetMax = new Vector2(-22f, -12f);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = crearTexto("Ayuda", area, fuente, new Color32(150, 152, 168, 255));
        var tx = crearTexto("Texto", area, fuente, colorTexto);
        foreach (var t in new[] { ph, tx })
        {
            var r = (RectTransform)t.transform;
            r.offsetMin = r.offsetMax = Vector2.zero;
            t.fontSize = 26;
            t.lineSpacing = 0f;
            t.overflowMode = TextOverflowModes.Overflow;
            // Arriba a la izquierda: con el texto centrado en vertical, al bajar de línea el cursor se descuadraba.
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TextWrappingModes.Normal;
        }
        ph.text = "Escribe tu respuesta...";
        ph.fontStyle = FontStyles.Italic;
        ayudaCampo = ph;
        campo = fondo.gameObject.AddComponent<TMP_InputField>();
        campo.textViewport = area;
        campo.textComponent = tx;
        campo.placeholder = ph;
        if (fuente != null) campo.fontAsset = fuente;
        campo.pointSize = 26f;
        campo.richText = false;   // lo que se escribe es texto plano (las etiquetas como <b> movían el cursor)
        campo.targetGraphic = img;
        campo.lineType = TMP_InputField.LineType.MultiLineSubmit;   // Enter envía; el texto largo baja de línea
        campo.caretColor = colorAcento;
        campo.customCaretColor = true;
        campo.caretWidth = 3;
        campo.selectionColor = new Color(colorAcento.r, colorAcento.g, colorAcento.b, 0.3f);
        campo.onSubmit.AddListener(_ => enviarRespuesta());

        // Botón IA: que conteste el agente emprendedor
        var ia = botonCaja("IA", filaRespuesta, -(alto + hueco), alto, Color.white, pedirAyuda);
        botonIA = ia.GetComponent<Button>();
        var tia = crearTexto("Texto", ia, fuente, colorAcento);
        var rt = (RectTransform)tia.transform; rt.offsetMin = rt.offsetMax = Vector2.zero;
        tia.text = "IA";
        tia.fontSize = 30;
        tia.alignment = TextAlignmentOptions.Center;
        tia.overflowMode = TextOverflowModes.Overflow;

        // Botón ▶: enviar
        var env = botonCaja("Enviar", filaRespuesta, 0f, alto, rosa, enviarRespuesta);
        botonEnviar = env.GetComponent<Button>();
        var icono = crear("Icono", env);
        icono.anchorMin = icono.anchorMax = new Vector2(0.5f, 0.5f);
        icono.sizeDelta = new Vector2(34f, 26f);
        icono.localEulerAngles = new Vector3(0f, 0f, 90f);   // la flecha ▼ girada apunta a la derecha
        var imgIcono = icono.gameObject.AddComponent<Image>();
        imgIcono.sprite = crearFlecha();
        imgIcono.raycastTarget = false;

        filaRespuesta.gameObject.SetActive(false);
    }

    RectTransform botonCaja(string n, RectTransform padre, float x, float lado, Color color, UnityEngine.Events.UnityAction accion)
    {
        var r = crear(n, padre);
        r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f);
        r.pivot = new Vector2(1f, 0.5f);
        r.sizeDelta = new Vector2(lado, lado);
        r.anchoredPosition = new Vector2(x, 0f);
        var img = r.gameObject.AddComponent<Image>();
        img.sprite = crearCampo();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.5f;
        img.color = color;
        var b = r.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var c = b.colors;
        c.highlightedColor = new Color(0.92f, 0.92f, 0.96f); c.pressedColor = new Color(0.8f, 0.8f, 0.86f);
        b.colors = c;
        b.onClick.AddListener(accion);
        return r;
    }

    // Recuadro gris claro con borde de color, para el campo y los botones.
    Sprite crearCampo()
    {
        const int tam = 32, radio = 8, borde = 12;
        var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color relleno = new Color32(238, 240, 247, 255);
        for (int y = 0; y < tam; y++)
            for (int x = 0; x < tam; x++)
            {
                float d = distanciaAlBorde(x + 0.5f, y + 0.5f, tam, radio);
                tex.SetPixel(x, y, d < 0f ? Color.clear : d < 3f ? colorAcento : relleno);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                             new Vector4(borde, borde, borde, borde));
    }

    RectTransform crear(string n, Transform padre)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    TextMeshProUGUI crearTexto(string n, RectTransform padre, TMP_FontAsset fuente, Color color)
    {
        var r = crear(n, padre);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(54f, 40f);
        r.offsetMax = new Vector2(-84f, -38f);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (fuente != null) t.font = fuente;
        t.fontSize = tamanoTexto;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.lineSpacing = 12f;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.overflowMode = TextOverflowModes.Page;
        t.raycastTarget = false;
        return t;
    }

    // Marco blanco con borde oscuro y una línea de color por dentro (9-slice, con píxeles marcados).
    Sprite crearMarco()
    {
        const int tam = 48, radio = 12, borde = 18;
        var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color blanco = new Color32(250, 250, 252, 255);
        for (int y = 0; y < tam; y++)
            for (int x = 0; x < tam; x++)
            {
                float d = distanciaAlBorde(x + 0.5f, y + 0.5f, tam, radio);
                Color c;
                if (d < 0f) c = Color.clear;
                else if (d < 3f) c = colorBorde;
                else if (d < 5f) c = blanco;
                else if (d < 7f) c = colorAcento;
                else c = blanco;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                             new Vector4(borde, borde, borde, borde));
    }

    // Distancia hacia dentro desde el borde de un rectángulo redondeado (negativa = fuera).
    static float distanciaAlBorde(float x, float y, int tam, int radio)
    {
        float cx = Mathf.Clamp(x, radio, tam - radio);
        float cy = Mathf.Clamp(y, radio, tam - radio);
        float dx = x - cx, dy = y - cy;
        if (dx != 0f || dy != 0f) return radio - Mathf.Sqrt(dx * dx + dy * dy);
        return Mathf.Min(Mathf.Min(x, tam - x), Mathf.Min(y, tam - y));
    }

    Sprite crearFlecha()
    {
        const int w = 15, h = 11;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int fila = h - 1 - y;                       // 0 arriba
                bool dentro = Mathf.Abs(x - (w - 1) / 2f) <= (w - 1) / 2f - fila * 0.7f;
                tex.SetPixel(x, y, dentro ? Color.white : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
