using UnityEngine;

// Gestos hechos por código sobre la animación de cualquier personaje de Kenney (mismos huesos):
//  - estrechar la mano: el brazo derecho apunta a un punto y, si se pide, lo sacude;
//  - bailar: salta, se mece de lado a lado y mueve los brazos arriba.
// Va después del Animator (LateUpdate), así se suma a la pose que ya tiene.
public class Gestos : MonoBehaviour
{
    public Vector3? manoHacia;   // punto del mundo al que va la mano derecha (null = mano normal)
    public bool sacudir;          // sacude la mano (apretón)
    public bool bailando;
    // Los jueces están sentados en la escena y su animación de pie no mueve cadera, torso ni piernas
    // (se quedarían a la altura de sentados, hundidos en el piso): mientras celebran copian esa parte
    // del cuerpo de otro personaje que sí está de pie.
    public Gestos piernasComo;
    public Vector3 hombroDerecho => brazoDer != null ? brazoDer.position : transform.position + Vector3.up;

    Transform torso, cabeza, brazoIzq, brazoDer, modelo, piernaIzq, piernaDer, raiz;
    Vector3 modeloPos, escalaBrazo = Vector3.one;
    float pesoMano, pesoBaile, yawBase, desfase;
    bool listo;

    void Awake() { preparar(); }

    void preparar()
    {
        if (listo) return;
        listo = true;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "torso") torso = t;
            else if (t.name == "head") cabeza = t;
            else if (t.name == "arm-left") brazoIzq = t;
            else if (t.name == "arm-right") brazoDer = t;
            else if (t.name == "leg-left") piernaIzq = t;
            else if (t.name == "leg-right") piernaDer = t;
            else if (t.name == "root") raiz = t;
        }
        if (brazoDer != null) escalaBrazo = brazoDer.localScale;
        var an = GetComponentInChildren<Animator>(true);
        modelo = an != null && an.transform != transform ? an.transform : null;
        if (modelo != null) modeloPos = modelo.localPosition;
        desfase = Random.Range(0f, 3f);
    }

    public void empezarBaile()
    {
        preparar();
        yawBase = transform.eulerAngles.y;
        bailando = true;
    }

    public void quieto()
    {
        manoHacia = null;
        sacudir = false;
        bailando = false;
        piernasComo = null;
        pesoMano = pesoBaile = 0f;
        if (brazoDer != null) brazoDer.localScale = escalaBrazo;
        if (modelo != null) modelo.localPosition = modeloPos;
    }

    void LateUpdate()
    {
        if (torso == null) return;
        if (piernasComo != null)
        {
            copiar(raiz, piernasComo.raiz);
            copiar(torso, piernasComo.torso);
            copiar(piernaIzq, piernasComo.piernaIzq);
            copiar(piernaDer, piernasComo.piernaDer);
        }
        float dt = Time.deltaTime;
        pesoMano = Mathf.MoveTowards(pesoMano, manoHacia.HasValue ? 1f : 0f, dt / 0.35f);
        pesoBaile = Mathf.MoveTowards(pesoBaile, bailando ? 1f : 0f, dt / 0.4f);
        float t = Time.time + desfase;

        if (pesoBaile > 0f)
        {
            float k = Mathf.SmoothStep(0f, 1f, pesoBaile);
            float s = Mathf.Sin(t * 5.6f);
            if (modelo != null) modelo.localPosition = modeloPos + Vector3.up * Mathf.Abs(s) * 0.32f * k;   // saltos
            transform.rotation = Quaternion.Euler(0f, yawBase + Mathf.Sin(t * 2.2f) * 40f * k, 0f);       // se mece
            torso.rotation = Quaternion.AngleAxis(s * 10f * k, transform.forward) * torso.rotation;
            Vector3 arriba = cabeza != null ? cabeza.position + Vector3.up * 0.7f : torso.position + Vector3.up;
            apuntar(brazoIzq, Vector3.left, arriba - transform.right * 0.4f + Vector3.up * Mathf.Sin(t * 11f) * 0.2f, k);
            apuntar(brazoDer, Vector3.right, arriba + transform.right * 0.4f + Vector3.up * Mathf.Cos(t * 11f) * 0.2f, k);
        }
        else if (modelo != null) modelo.localPosition = modeloPos;

        if (brazoDer != null) brazoDer.localScale = escalaBrazo;
        if (pesoMano > 0f && manoHacia.HasValue)
        {
            float k = Mathf.SmoothStep(0f, 1f, pesoMano);
            Vector3 punto = manoHacia.Value + (sacudir ? Vector3.up * Mathf.Sin(Time.time * 16f) * 0.06f : Vector3.zero);
            apuntar(brazoDer, Vector3.right, punto, k);
            // El brazo se estira lo justo para llegar a la mano del otro (estilo caricatura).
            float largo = brazoDer.TransformVector(new Vector3(0.28f, 0f, 0f)).magnitude;
            float estirar = Mathf.Clamp(Vector3.Distance(brazoDer.position, punto) / Mathf.Max(0.01f, largo), 1f, 6f);
            brazoDer.localScale = new Vector3(escalaBrazo.x * Mathf.Lerp(1f, estirar, k), escalaBrazo.y, escalaBrazo.z);
        }
    }

    static void copiar(Transform a, Transform de)
    {
        if (a == null || de == null) return;
        a.localPosition = de.localPosition;
        a.localRotation = de.localRotation;
    }

    // El brazo izquierdo se extiende hacia -X de su hueso y el derecho hacia +X.
    static void apuntar(Transform brazo, Vector3 haciaLaMano, Vector3 punto, float k)
    {
        if (brazo == null) return;
        Vector3 actual = brazo.TransformDirection(haciaLaMano);
        Quaternion giro = Quaternion.FromToRotation(actual, punto - brazo.position);
        brazo.rotation = Quaternion.Slerp(Quaternion.identity, giro, k) * brazo.rotation;
    }
}
