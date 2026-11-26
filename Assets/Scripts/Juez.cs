using System.Collections;
using UnityEngine;

public enum Especialidad { financiero, tecnologico, mercado }
public enum EstadoJuez { esperando_turno, evaluando, con_pregunta_pendiente, invirtio, retirado }

// Agente Juez: en su turno pregunta, invierte o se retira.
// Al retirarse se baja de la silla, se gira a la derecha y se va caminando fuera de la escena.
public class Juez : MonoBehaviour
{
    public Especialidad especialidad;
    public EstadoJuez estado = EstadoJuez.esperando_turno;
    public Vector3 posicion => transform.position;

    [Header("Salida caminando")]
    public float velocidad = 2.4f;        // unidades por segundo
    public float xSalida = 12f;           // al pasar esta X ya no se ve en cámara
    public float alturaPiso = 0f;

    public bool saliendo { get; private set; }
    public Vector3 posicionInicial { get { guardar(); return posInicial; } }

    Animator animador;
    RuntimeAnimatorController controlSentado, controlCaminar;
    Vector3 posInicial;
    Quaternion rotInicial;
    bool guardado;

    void Awake() { guardar(); }

    void guardar()
    {
        if (guardado) return;
        guardado = true;
        posInicial = transform.position;
        rotInicial = transform.rotation;
        animador = GetComponentInChildren<Animator>(true);
        if (animador != null) controlSentado = animador.runtimeAnimatorController;
        controlCaminar = Resources.Load<RuntimeAnimatorController>("Animaciones/Juez_Caminar");
    }

    // Lo que dice se muestra en la caja de diálogo (DialogoNovela) desde RondaManager.
    public void preguntar()
    {
        estado = EstadoJuez.con_pregunta_pendiente;
    }

    // Invierte y se queda en la mesa: la sesión termina con el emprendedor ganando.
    public void invertir()
    {
        estado = EstadoJuez.invirtio;
    }

    public void retirarse()
    {
        guardar();
        estado = EstadoJuez.retirado;
        if (gameObject.activeInHierarchy) StartCoroutine(salirCaminando());
        else gameObject.SetActive(false);
    }

    IEnumerator salirCaminando()
    {
        saliendo = true;
        yield return new WaitForSeconds(0.9f);   // da tiempo a la cámara de abrir la toma
        if (animador != null && controlCaminar != null) animador.runtimeAnimatorController = controlCaminar;

        // Se baja de la silla y se gira hacia la derecha de la pantalla (+X).
        Vector3 desde = transform.position;
        Vector3 hasta = new Vector3(desde.x + 0.4f, alturaPiso, desde.z);
        Quaternion rotDesde = transform.rotation, rotHasta = Quaternion.Euler(0f, 90f, 0f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(desde, hasta, k);
            transform.rotation = Quaternion.Slerp(rotDesde, rotHasta, k);
            yield return null;
        }
        transform.SetPositionAndRotation(hasta, rotHasta);

        // Camina hasta salir de cuadro.
        while (transform.position.x < xSalida)
        {
            transform.position += Vector3.right * velocidad * Time.deltaTime;
            yield return null;
        }
        saliendo = false;
        gameObject.SetActive(false);
    }

    public void volverALaMesa()
    {
        guardar();
        StopAllCoroutines();
        saliendo = false;
        estado = EstadoJuez.esperando_turno;
        transform.SetPositionAndRotation(posInicial, rotInicial);
        if (animador != null && controlSentado != null) animador.runtimeAnimatorController = controlSentado;
        gameObject.SetActive(true);
    }
}
