using UnityEngine;

// Música de fondo en bucle. Baja su volumen mientras un personaje habla para que se oigan las voces.
// El archivo va en Assets/Resources/Audio/musica_shark_tank.ogg (no se sube al repo: ver README).
// Si no está, la escena funciona igual, sin música.
public class MusicaFondo : MonoBehaviour
{
    public string recurso = "Audio/musica_shark_tank";
    [Range(0f, 1f)] public float volumen = 0.32f;
    [Range(0f, 1f)] public float volumenAlHablar = 0.16f;
    public float segundosEntrada = 2.5f;

    public bool activa { get; private set; } = true;
    public bool disponible => fuente != null && fuente.clip != null;

    AudioSource fuente;
    DialogoNovela dialogo;
    float nivel;

    void Awake()
    {
        dialogo = GetComponent<DialogoNovela>();
        var clip = Resources.Load<AudioClip>(recurso);
        if (clip == null) return;
        fuente = gameObject.AddComponent<AudioSource>();
        fuente.clip = clip;
        fuente.loop = true;
        fuente.playOnAwake = false;
        fuente.spatialBlend = 0f;
        fuente.volume = 0f;
        activa = PlayerPrefs.GetInt("Musica", 1) == 1;
    }

    void Start()
    {
        if (disponible) fuente.Play();
    }

    void Update()
    {
        if (!disponible) return;
        bool hablando = dialogo != null && dialogo.ocupado;
        float objetivo = !activa ? 0f : hablando ? volumenAlHablar : volumen;
        // Entrada suave al empezar y cambios de volumen sin saltos.
        nivel = Mathf.MoveTowards(nivel, objetivo, Time.unscaledDeltaTime / Mathf.Max(0.1f, segundosEntrada) * volumen * 2f);
        fuente.volume = nivel;
    }

    public void alternar()
    {
        activa = !activa;
        PlayerPrefs.SetInt("Musica", activa ? 1 : 0);
    }
}
