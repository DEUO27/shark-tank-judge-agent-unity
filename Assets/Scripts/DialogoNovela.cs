using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Caja de diálogo estilo novela visual / Pokémon: el personaje que habla aparece de frente
// y abajo su caja con el texto letra por letra. Si el texto no cabe se parte en páginas.
// Se avanza con Espacio, Enter o clic en la caja.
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
        ocupado = false;
        esperando = false;
        alTerminar = null;
        if (raiz != null) raiz.SetActive(false);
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
