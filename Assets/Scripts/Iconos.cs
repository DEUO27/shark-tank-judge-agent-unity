using System;
using UnityEngine;

// Íconos de la barra de la partida, dibujados por código (sin imágenes ni fuentes):
// voces (globo de diálogo), música (notas), cámara (cámara de cine), menú (casa) y la raya de "apagado".
// Cada figura se describe con distancias a su borde (negativo = dentro), así sale con bordes suaves.
public static class Iconos
{
    const int tam = 96;

    public static Sprite voz() => crear(p =>
    {
        float globo = caja(p, new Vector2(0f, 0.15f), new Vector2(0.82f, 0.55f), 0.3f);
        float cola = poligono(p, new Vector2(-0.6f, -0.85f), new Vector2(-0.05f, -0.3f), new Vector2(-0.5f, -0.3f));
        float d = Mathf.Min(globo, cola);
        foreach (float x in new[] { -0.36f, 0f, 0.36f })
            d = Mathf.Max(d, -circulo(p, new Vector2(x, 0.15f), 0.11f));
        return d;
    });

    public static Sprite musica() => crear(p =>
    {
        float d = circulo(p, new Vector2(-0.45f, -0.55f), 0.24f);
        d = Mathf.Min(d, circulo(p, new Vector2(0.45f, -0.4f), 0.24f));
        d = Mathf.Min(d, segmento(p, new Vector2(-0.24f, -0.5f), new Vector2(-0.24f, 0.62f), 0.075f));
        d = Mathf.Min(d, segmento(p, new Vector2(0.66f, -0.35f), new Vector2(0.66f, 0.77f), 0.075f));
        d = Mathf.Min(d, segmento(p, new Vector2(-0.24f, 0.6f), new Vector2(0.66f, 0.75f), 0.13f));
        return d;
    });

    public static Sprite camara() => crear(p =>
    {
        float cuerpo = caja(p, new Vector2(-0.18f, -0.08f), new Vector2(0.6f, 0.42f), 0.12f);
        float lente = poligono(p, new Vector2(0.38f, -0.08f), new Vector2(0.92f, -0.48f), new Vector2(0.92f, 0.32f));
        float rollo1 = circulo(p, new Vector2(-0.48f, 0.55f), 0.22f);
        float rollo2 = circulo(p, new Vector2(0.08f, 0.55f), 0.22f);
        return Mathf.Min(Mathf.Min(cuerpo, lente), Mathf.Min(rollo1, rollo2));
    });

    public static Sprite casa() => crear(p =>
    {
        float techo = poligono(p, new Vector2(-0.9f, 0.02f), new Vector2(0.9f, 0.02f), new Vector2(0f, 0.86f));
        float cuerpo = caja(p, new Vector2(0f, -0.4f), new Vector2(0.62f, 0.46f), 0.06f);
        float puerta = caja(p, new Vector2(0f, -0.62f), new Vector2(0.17f, 0.3f), 0.05f);
        return Mathf.Max(Mathf.Min(techo, cuerpo), -puerta);
    });

    public static Sprite raya() => crear(p => segmento(p, new Vector2(-0.82f, -0.82f), new Vector2(0.82f, 0.82f), 0.1f));

    // ---------- Dibujo ----------

    static Sprite crear(Func<Vector2, float> forma)
    {
        var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[tam * tam];
        float pixel = 2f / tam;
        for (int y = 0; y < tam; y++)
            for (int x = 0; x < tam; x++)
            {
                var p = new Vector2((x + 0.5f) / tam * 2f - 1f, (y + 0.5f) / tam * 2f - 1f);
                float a = Mathf.Clamp01(0.5f - forma(p) / pixel);
                px[y * tam + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f);
    }

    static float circulo(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float caja(Vector2 p, Vector2 c, Vector2 mitad, float radio)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - mitad + Vector2.one * radio;
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radio;
    }

    static float segmento(Vector2 p, Vector2 a, Vector2 b, float grosor)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - grosor;
    }

    // Polígono convexo: la mayor de las distancias a cada lado (sirve para bordes suaves).
    static float poligono(Vector2 p, params Vector2[] v)
    {
        // Orienta los lados para que la normal apunte hacia afuera sin importar el orden de los vértices.
        Vector2 centro = Vector2.zero;
        foreach (var q in v) centro += q;
        centro /= v.Length;
        float d = float.MinValue;
        for (int i = 0; i < v.Length; i++)
        {
            Vector2 a = v[i], b = v[(i + 1) % v.Length];
            Vector2 n = new Vector2(b.y - a.y, a.x - b.x).normalized;
            if (Vector2.Dot(centro - a, n) > 0f) n = -n;
            d = Mathf.Max(d, Vector2.Dot(p - a, n));
        }
        return d;
    }
}
