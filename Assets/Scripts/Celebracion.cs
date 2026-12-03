using System.Collections;
using UnityEngine;

// Al cerrar un trato: el juez se levanta y rodea la mesa, el emprendedor baja de su plataforma,
// se encuentran enfrente de la mesa y se dan la mano. Sale confeti y la interfaz dice "¡Ganaste!".
// Si se deja un rato, los dos empiezan a saltar y bailar (y sigue cayendo confeti).
public class Celebracion : MonoBehaviour
{
    public float velocidad = 2.4f;
    public float segundosAntesDeBailar = 4f;

    public bool activa { get; private set; }
    public bool apreton { get; private set; }     // ya se dieron la mano (la UI muestra "¡Ganaste!")
    public bool bailando { get; private set; }
    public Vector3 centro { get; private set; }   // entre los dos, para la cámara
    public Vector3 frente { get; private set; }   // lado desde el que se ven bien los dos
    public Juez juez { get; private set; }

    Emprendedor emprendedor;
    Animator animEmp;
    RuntimeAnimatorController parado, caminar;
    Vector3 posEmp;
    Quaternion rotEmp;
    Gestos gEmp, gJuez;
    ParticleSystem confeti;
    Coroutine rutina;
    bool guardado, irJuezTermino;

    void guardar()
    {
        if (guardado) return;
        guardado = true;
        emprendedor = FindFirstObjectByType<Emprendedor>(FindObjectsInactive.Include);
        if (emprendedor == null) return;
        animEmp = emprendedor.GetComponentInChildren<Animator>(true);
        parado = animEmp != null ? animEmp.runtimeAnimatorController : null;
        caminar = Resources.Load<RuntimeAnimatorController>("Animaciones/Juez_Caminar");
        posEmp = emprendedor.transform.position;
        rotEmp = emprendedor.transform.rotation;
    }

    void Start() { guardar(); }

    public void iniciar(Juez quien)
    {
        guardar();
        detener();
        if (quien == null || emprendedor == null) return;
        juez = quien;
        activa = true;
        rutina = StartCoroutine(secuencia());
    }

    // Deja todo como estaba (el juez lo regresa RondaManager con volverALaMesa).
    public void detener()
    {
        StopAllCoroutines();   // la secuencia y las caminatas o esperas que lanzó
        rutina = null;
        activa = apreton = bailando = false;
        if (gEmp != null) gEmp.quieto();
        if (gJuez != null) gJuez.quieto();
        if (emprendedor != null)
        {
            emprendedor.transform.SetPositionAndRotation(posEmp, rotEmp);
            if (animEmp != null && parado != null) animEmp.runtimeAnimatorController = parado;
        }
        if (confeti != null) Destroy(confeti.gameObject);
        juez = null;
    }

    IEnumerator secuencia()
    {
        gEmp = gestosDe(emprendedor.gameObject);
        gJuez = gestosDe(juez.gameObject);
        var animJuez = juez.GetComponentInChildren<Animator>(true);

        // ---------- Recorridos ----------
        Vector3 p = juez.posicionInicial, e = posEmp;
        Vector3 c, largo, corto; float mitadLargo, mitadCorto;
        medirMesa(p, out c, out largo, out corto, out mitadLargo, out mitadCorto);
        float a = Vector3.Dot(p - c, largo), b = Vector3.Dot(p - c, corto);
        float ladoFrente = Mathf.Sign(Vector3.Dot(e - c, corto));
        float extremo = a >= 0f ? 1f : -1f;
        Vector3 piso(Vector3 v) => new Vector3(v.x, 0f, v.z);
        // Primero da un paso atrás (detrás de las sillas), así no atraviesa a los otros jueces.
        float detras = b - ladoFrente * 0.9f;
        Vector3 atras = piso(c + largo * a + corto * detras);
        Vector3 w1 = piso(c + largo * extremo * (mitadLargo + 0.7f) + corto * detras);
        Vector3 w2 = piso(c + largo * extremo * (mitadLargo + 0.7f) + corto * ladoFrente * (mitadCorto + 0.9f));
        // Se encuentran en medio del escenario, entre la plataforma del emprendedor y la mesa.
        Vector3 medioEscenario = piso((e + c) * 0.5f);
        Vector3 ejeEscenario = piso(c - e).normalized;
        Vector3 mJuez = medioEscenario + ejeEscenario * 0.95f;
        Vector3 mEmp = medioEscenario - ejeEscenario * 0.95f;

        centro = (mJuez + mEmp) * 0.5f + Vector3.up * 0.9f;
        Vector3 f = Vector3.Cross(Vector3.up, (mEmp - mJuez).normalized);
        Camera cam = Camera.main;
        if (cam != null && Vector3.Dot(f, cam.transform.position - centro) < 0f) f = -f;
        frente = f;

        // ---------- Caminan los dos ----------
        if (animJuez != null && caminar != null) animJuez.runtimeAnimatorController = caminar;
        var irJuez = StartCoroutine(recorrer(juez.transform, new[] { atras, w1, w2, mJuez }, true));
        yield return new WaitForSeconds(0.8f);   // el emprendedor sale un poco después
        // Solo anima la caminata mientras se mueve; al llegar se queda parado esperando al juez, mirándolo.
        if (animEmp != null && caminar != null) animEmp.runtimeAnimatorController = caminar;
        yield return recorrer(emprendedor.transform, new[] { mEmp }, false);
        if (animEmp != null && parado != null) animEmp.runtimeAnimatorController = parado;
        irJuezTermino = false;
        var esperar = StartCoroutine(mirarMientras(emprendedor.transform, juez.transform, () => irJuezTermino));
        yield return irJuez;
        irJuezTermino = true;
        yield return esperar;

        // ---------- Se miran y se dan la mano ----------
        if (animJuez != null && parado != null) animJuez.runtimeAnimatorController = parado;
        if (animEmp != null && parado != null) animEmp.runtimeAnimatorController = parado;
        gJuez.piernasComo = gEmp;   // de pie, con las piernas rectas
        yield return girar(juez.transform, mEmp - mJuez, emprendedor.transform, mJuez - mEmp);
        gJuez.piernasComo = gEmp;
        yield return null;   // un cuadro para que la pose de pie ya esté aplicada
        // Las dos manos derechas se encuentran entre los hombros, un poco abajo.
        Vector3 manos = (gEmp.hombroDerecho + gJuez.hombroDerecho) * 0.5f - Vector3.up * 0.12f;
        gEmp.manoHacia = manos; gJuez.manoHacia = manos;
        yield return new WaitForSeconds(0.45f);
        gEmp.sacudir = gJuez.sacudir = true;
        apreton = true;
        lanzarConfeti(260);
        yield return new WaitForSeconds(2.2f);
        gEmp.sacudir = gJuez.sacudir = false;
        gEmp.manoHacia = gJuez.manoHacia = null;

        // ---------- Si se queda un rato: a bailar ----------
        yield return new WaitForSeconds(segundosAntesDeBailar);
        bailando = true;
        gEmp.empezarBaile();
        gJuez.empezarBaile();

        // Mientras saltan se separan y se mueven cada uno por su lado (sin encimarse).
        Vector3 eje = (mEmp - mJuez).normalized, lado = Vector3.Cross(Vector3.up, eje);
        Vector3 medio = (mJuez + mEmp) * 0.5f;
        Vector3 baseEmp = medio + eje * 1.0f, baseJuez = medio - eje * 1.0f;
        Vector3 desdeEmp = emprendedor.transform.position, desdeJuez = juez.transform.position;
        float empieza = Time.time, siguienteConfeti = Time.time + 2.5f;
        while (true)
        {
            float t = Time.time - empieza;
            float entrar = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.8f));
            Vector3 vaivenEmp = lado * Mathf.Sin(t * 1.4f) * 0.55f + eje * (Mathf.Sin(t * 0.9f) * 0.25f + 0.1f);
            Vector3 vaivenJuez = lado * Mathf.Sin(t * 1.4f + 2.2f) * 0.55f - eje * (Mathf.Sin(t * 0.9f + 1.3f) * 0.25f + 0.1f);
            emprendedor.transform.position = Vector3.Lerp(desdeEmp, baseEmp + vaivenEmp * entrar, entrar);
            juez.transform.position = Vector3.Lerp(desdeJuez, baseJuez + vaivenJuez * entrar, entrar);
            if (Time.time >= siguienteConfeti)
            {
                siguienteConfeti = Time.time + 2.5f;
                if (confeti != null) confeti.Emit(70);
            }
            yield return null;
        }
    }

    static Gestos gestosDe(GameObject g)
    {
        var x = g.GetComponent<Gestos>();
        return x != null ? x : g.AddComponent<Gestos>();
    }

    // Centro, ejes y medidas de la mesa (en el mundo), para rodearla sin atravesarla.
    void medirMesa(Vector3 juezPos, out Vector3 c, out Vector3 largo, out Vector3 corto, out float mitadLargo, out float mitadCorto)
    {
        MeshFilter mesa = null;
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            if (mf.name == "table" && mf.sharedMesh != null) { mesa = mf; break; }
        if (mesa == null)
        {
            // Sin mesa: se encuentran a medio camino.
            c = juezPos; largo = Vector3.right; corto = Vector3.forward; mitadLargo = mitadCorto = 0.5f;
            return;
        }
        Bounds lb = mesa.sharedMesh.bounds;
        Transform t = mesa.transform;
        c = t.TransformPoint(lb.center);
        Vector3 ex = t.TransformVector(new Vector3(lb.extents.x, 0f, 0f));
        Vector3 ez = t.TransformVector(new Vector3(0f, 0f, lb.extents.z));
        ex.y = 0f; ez.y = 0f;
        if (ex.magnitude >= ez.magnitude) { largo = ex.normalized; mitadLargo = ex.magnitude; corto = ez.normalized; mitadCorto = ez.magnitude; }
        else { largo = ez.normalized; mitadLargo = ez.magnitude; corto = ex.normalized; mitadCorto = ex.magnitude; }
    }

    IEnumerator recorrer(Transform quien, Vector3[] puntos, bool bajarDeLaSilla)
    {
        foreach (var destino in puntos)
        {
            Vector3 desde = quien.position;
            Vector3 plano = new Vector3(destino.x - desde.x, 0f, destino.z - desde.z);
            float distancia = plano.magnitude;
            if (distancia < 0.01f) { quien.position = destino; continue; }
            Quaternion mirar = Quaternion.LookRotation(plano.normalized, Vector3.up);
            float duracion = Mathf.Max(0.15f, distancia / velocidad);
            for (float t = 0f; t < 1f; t += Time.deltaTime / duracion)
            {
                quien.position = Vector3.Lerp(desde, destino, t);
                quien.rotation = Quaternion.Slerp(quien.rotation, mirar, 1f - Mathf.Exp(-Time.deltaTime * 12f));
                yield return null;
            }
            quien.position = destino;
        }
    }

    // Mientras espera, quien ya llegó sigue con la mirada al que todavía camina.
    IEnumerator mirarMientras(Transform quien, Transform aQuien, System.Func<bool> listo)
    {
        while (!listo())
        {
            Vector3 hacia = aQuien.position - quien.position;
            hacia.y = 0f;
            if (hacia.sqrMagnitude > 0.0001f)
                quien.rotation = Quaternion.Slerp(quien.rotation, Quaternion.LookRotation(hacia.normalized), 1f - Mathf.Exp(-Time.deltaTime * 6f));
            yield return null;
        }
    }

    IEnumerator girar(Transform a, Vector3 haciaA, Transform b, Vector3 haciaB)
    {
        haciaA.y = 0f; haciaB.y = 0f;
        Quaternion ra0 = a.rotation, rb0 = b.rotation;
        Quaternion ra = Quaternion.LookRotation(haciaA.normalized), rb = Quaternion.LookRotation(haciaB.normalized);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            a.rotation = Quaternion.Slerp(ra0, ra, k);
            b.rotation = Quaternion.Slerp(rb0, rb, k);
            yield return null;
        }
        a.rotation = ra; b.rotation = rb;
    }

    void lanzarConfeti(int cuantos)
    {
        if (confeti == null)
        {
            var go = new GameObject("Confeti");
            go.transform.position = centro + Vector3.up * 2.6f;
            confeti = go.AddComponent<ParticleSystem>();
            confeti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = confeti.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 5f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;
            var colores = new Gradient { mode = GradientMode.Fixed };
            colores.SetKeys(new[]
            {
                new GradientColorKey(new Color32(236, 64, 150, 255), 0.2f), new GradientColorKey(new Color32(0, 214, 230, 255), 0.4f),
                new GradientColorKey(new Color32(255, 200, 60, 255), 0.6f), new GradientColorKey(new Color32(70, 220, 120, 255), 0.8f),
                new GradientColorKey(new Color32(160, 110, 255, 255), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colores) { mode = ParticleSystemGradientMode.RandomColor };
            var em = confeti.emission;
            em.rateOverTime = 0f;
            var forma = confeti.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(2.6f, 0.2f, 1.6f);
            var giro = confeti.rotationOverLifetime;
            giro.enabled = true;
            giro.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var ruido = confeti.noise;
            ruido.enabled = true;
            ruido.strength = 0.4f;
            ruido.frequency = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var baseMat = Resources.Load<Material>("Materiales/Lagrima");
            if (baseMat != null)
            {
                var m = new Material(baseMat);
                m.mainTexture = Texture2D.whiteTexture;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                r.material = m;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            confeti.Play();
        }
        confeti.Emit(cuantos);
    }
}
