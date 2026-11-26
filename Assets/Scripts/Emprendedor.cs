using System.Collections;
using UnityEngine;

// Agente Emprendedor: presenta la idea y responde las preguntas de los jueces.
// Lo que dice se muestra en la caja de diálogo (DialogoNovela) desde RondaManager.
// Si pierde, llora: se tapa la cara con las manos, agacha la cabeza, solloza y le caen lágrimas.
// El modelo no trae animación de llorar, así que la pose se arma moviendo sus huesos por código
// encima de la animación de reposo.
public class Emprendedor : MonoBehaviour
{
    public string nombre = "Emprendedor";
    public Vector3 posicion => transform.position;

    [Header("Llanto")]
    public float segundosParaLlorar = 0.7f;   // cuánto tarda en llevarse las manos a la cara
    public bool llorando { get; private set; }

    Transform torso, cabeza, brazoIzq, brazoDer;
    float peso;                       // 0 = normal, 1 = llorando del todo
    ParticleSystem[] lagrimas;
    Coroutine sollozos;
    VozAnimalese voz;
    readonly VozAnimalese.Perfil vozLlanto = new VozAnimalese.Perfil(330f, 0.12f, 0.11f);
    static Material materialLagrima;

    void Awake()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "torso") torso = t;
            else if (t.name == "head") cabeza = t;
            else if (t.name == "arm-left") brazoIzq = t;
            else if (t.name == "arm-right") brazoDer = t;
        }
    }

    public void llorar()
    {
        if (llorando) return;
        llorando = true;
        if (lagrimas == null) crearLagrimas();
        if (lagrimas != null) foreach (var p in lagrimas) p.Play();
        if (voz == null) voz = FindFirstObjectByType<VozAnimalese>();
        sollozos = StartCoroutine(sollozar());
    }

    public void dejarDeLlorar()
    {
        llorando = false;
        if (sollozos != null) { StopCoroutine(sollozos); sollozos = null; }
        if (lagrimas != null) foreach (var p in lagrimas) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        peso = 0f;
    }

    // Va después del Animator: toma la pose de reposo y le suma la de llorar.
    void LateUpdate()
    {
        peso = Mathf.MoveTowards(peso, llorando ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, segundosParaLlorar));
        if (peso <= 0f || torso == null || cabeza == null) return;
        float k = Mathf.SmoothStep(0f, 1f, peso);

        // Sollozo: sacudidas rápidas que van y vienen.
        float sollozo = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * (0.55f + 0.45f * Mathf.Sin(Time.time * 1.7f));
        Vector3 derecha = transform.right;
        torso.rotation = Quaternion.AngleAxis((7f + sollozo * 3f) * k, derecha) * torso.rotation;
        cabeza.rotation = Quaternion.AngleAxis((9f + sollozo * 2f) * k, derecha) * cabeza.rotation;

        // Manos a la cara: cada brazo apunta a un ojo (el brazo izquierdo se extiende hacia -X de su hueso, el derecho hacia +X).
        apuntar(brazoIzq, Vector3.left, k);
        apuntar(brazoDer, Vector3.right, k);
    }

    void apuntar(Transform brazo, Vector3 haciaLaMano, float k)
    {
        if (brazo == null) return;
        float lado = Mathf.Sign(cabeza.InverseTransformPoint(brazo.position).x);
        Vector3 ojo = cabeza.TransformPoint(new Vector3(0.06f * lado, 0.17f, 0.26f));
        Vector3 actual = brazo.TransformDirection(haciaLaMano);
        Quaternion giro = Quaternion.FromToRotation(actual, ojo - brazo.position);
        brazo.rotation = Quaternion.Slerp(Quaternion.identity, giro, k) * brazo.rotation;
    }

    // "Buaa... buaa": sílabas agudas que bajan de tono, con pausas.
    IEnumerator sollozar()
    {
        yield return new WaitForSeconds(segundosParaLlorar);
        while (llorando)
        {
            int veces = Random.Range(2, 4);
            for (int i = 0; i < veces && llorando; i++)
            {
                if (voz != null) voz.silaba(i == 0 ? 'u' : 'a', vozLlanto, 1.08f - i * 0.1f);
                yield return new WaitForSeconds(0.16f);
            }
            yield return new WaitForSeconds(Random.Range(0.9f, 1.5f));
        }
    }

    void crearLagrimas()
    {
        if (cabeza == null) return;
        if (materialLagrima == null)
        {
            var baseMat = Resources.Load<Material>("Materiales/Lagrima");
            if (baseMat == null) return;
            materialLagrima = new Material(baseMat);
            materialLagrima.mainTexture = gota();
            if (materialLagrima.HasProperty("_BaseMap")) materialLagrima.SetTexture("_BaseMap", materialLagrima.mainTexture);
        }
        lagrimas = new ParticleSystem[2];
        for (int i = 0; i < 2; i++)
        {
            float lado = i == 0 ? -1f : 1f;
            var go = new GameObject("Lagrimas");
            go.transform.SetParent(cabeza, false);
            go.transform.localPosition = new Vector3(0.09f * lado, 0.12f, 0.2f);
            go.transform.localRotation = Quaternion.Euler(-30f, 35f * lado, 0f);   // hacia el frente y hacia afuera
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 0.9f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
            main.startColor = new Color(0.55f, 0.82f, 1f, 0.95f);
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = ps.emission;
            em.rateOverTime = 16f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.015f;
            var tam = ps.sizeOverLifetime;
            tam.enabled = true;
            tam.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.5f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = materialLagrima;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lagrimas[i] = ps;
        }
    }

    // Círculo suave para cada gota.
    static Texture2D gota()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) * 4f);
                float brillo = Mathf.Clamp01(1.2f - Mathf.Sqrt((dx + 0.3f) * (dx + 0.3f) + (dy - 0.3f) * (dy - 0.3f)) * 2f);
                byte c = (byte)(200 + 55 * brillo);
                px[y * n + x] = new Color32(c, c, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
