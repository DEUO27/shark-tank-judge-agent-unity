using System.Collections.Generic;
using UnityEngine;

// Voces estilo Animal Crossing ("animalese"): cada letra que aparece en la caja suena como una
// sílaba corta. El sonido se genera por código (sin grabaciones): un tono con la altura de voz del
// personaje y el "color" de una vocal (a, e, i, o, u), así suena a balbuceo.
public class VozAnimalese : MonoBehaviour
{
    [System.Serializable]
    public class Perfil
    {
        public float tono = 200f;         // Hz: más alto = voz más aguda
        public float variacion = 0.06f;   // cambio de tono al azar entre sílabas
        public float duracion = 0.075f;   // segundos por sílaba
        public Perfil(float tono, float variacion = 0.06f, float duracion = 0.075f)
        { this.tono = tono; this.variacion = variacion; this.duracion = duracion; }
    }

    public bool activa = true;
    [Range(0f, 1f)] public float volumen = 0.45f;
    [Tooltip("Una sílaba cada cuántas letras")]
    public int letrasPorSilaba = 2;
    public float separacionMinima = 0.055f;

    AudioSource fuente;
    readonly Dictionary<(float, int), AudioClip> cache = new Dictionary<(float, int), AudioClip>();
    float ultimo;
    int contador;
    const int frecuencia = 22050;

    // Formantes de cada vocal (Hz): a, e, i, o, u
    static readonly float[,] formantes = { { 800, 1200 }, { 450, 1900 }, { 300, 2300 }, { 500, 900 }, { 350, 750 } };

    void Awake()
    {
        fuente = gameObject.AddComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.spatialBlend = 0f;
    }

    public void reiniciar() { contador = 0; }

    // Se llama por cada letra nueva que aparece en la caja.
    public void letra(char c, Perfil perfil)
    {
        if (!activa || perfil == null || !char.IsLetterOrDigit(c)) return;
        if (contador++ % Mathf.Max(1, letrasPorSilaba) != 0) return;
        if (Time.unscaledTime - ultimo < separacionMinima) return;
        ultimo = Time.unscaledTime;

        int vocal = vocalDe(c);
        if (!cache.TryGetValue((perfil.tono, vocal), out var clip))
        {
            clip = sintetizar(perfil.tono, vocal, perfil.duracion);
            cache[(perfil.tono, vocal)] = clip;
        }
        fuente.pitch = 1f + Random.Range(-perfil.variacion, perfil.variacion);
        fuente.PlayOneShot(clip, volumen);
    }

    // Una sílaba suelta, sin contar letras (para sollozos y efectos). altura multiplica el tono.
    public void silaba(char c, Perfil perfil, float altura = 1f)
    {
        if (!activa || perfil == null) return;
        int vocal = vocalDe(c);
        if (!cache.TryGetValue((perfil.tono, vocal), out var clip))
        {
            clip = sintetizar(perfil.tono, vocal, perfil.duracion);
            cache[(perfil.tono, vocal)] = clip;
        }
        fuente.pitch = altura + Random.Range(-perfil.variacion, perfil.variacion);
        fuente.PlayOneShot(clip, volumen);
    }

    static int vocalDe(char c)
    {
        switch (char.ToLowerInvariant(c))
        {
            case 'a': case 'á': return 0;
            case 'e': case 'é': return 1;
            case 'i': case 'í': case 'y': return 2;
            case 'o': case 'ó': return 3;
            case 'u': case 'ú': case 'w': return 4;
            default: return char.ToLowerInvariant(c) % 5;   // consonantes: una vocal fija por letra
        }
    }

    // Suma de armónicos de la voz, cada uno reforzado si cae cerca de un formante de la vocal.
    static AudioClip sintetizar(float f0, int vocal, float duracion)
    {
        int n = Mathf.CeilToInt(duracion * frecuencia);
        var datos = new float[n];
        float f1 = formantes[vocal, 0], f2 = formantes[vocal, 1];
        int armonicos = Mathf.Max(1, Mathf.FloorToInt(4000f / f0));
        var amp = new float[armonicos + 1];
        for (int k = 1; k <= armonicos; k++)
        {
            float f = k * f0;
            float g1 = 1f / (1f + Mathf.Pow((f - f1) / 110f, 2f));
            float g2 = 0.6f / (1f + Mathf.Pow((f - f2) / 160f, 2f));
            amp[k] = (0.25f + g1 + g2) / k;
        }
        var fase = new double[armonicos + 1];
        float maximo = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float f = f0 * (1.04f - 0.08f * t);                  // baja un poco al final, como al hablar
            float s = 0f;
            for (int k = 1; k <= armonicos; k++)
            {
                fase[k] += 2.0 * System.Math.PI * k * f / frecuencia;
                s += amp[k] * (float)System.Math.Sin(fase[k]);
            }
            float ataque = Mathf.Clamp01(i / (0.006f * frecuencia));
            float caida = Mathf.Clamp01((n - i) / (0.03f * frecuencia));
            datos[i] = s * ataque * caida;
            maximo = Mathf.Max(maximo, Mathf.Abs(datos[i]));
        }
        if (maximo > 0f) for (int i = 0; i < n; i++) datos[i] *= 0.8f / maximo;
        var clip = AudioClip.Create("silaba_" + f0 + "_" + vocal, n, 1, frecuencia, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
