using UnityEngine;

public enum Especialidad { financiero, tecnologico, mercado }
public enum EstadoJuez { esperando_turno, evaluando, con_pregunta_pendiente, invirtio, retirado }

// Agente Juez: en su turno pregunta, invierte o se retira.
public class Juez : MonoBehaviour
{
    public Especialidad especialidad;
    public EstadoJuez estado = EstadoJuez.esperando_turno;
    public Vector3 posicion => transform.position;
    public GloboDialogo globo;

    public void preguntar(string pregunta)
    {
        estado = EstadoJuez.con_pregunta_pendiente;
        if (globo != null) globo.aparecer("Juez " + especialidad, pregunta);
    }

    public void invertir()
    {
        estado = EstadoJuez.invirtio;
        gameObject.SetActive(false); // sale de la mesa
    }

    public void retirarse()
    {
        estado = EstadoJuez.retirado;
        gameObject.SetActive(false); // sale de la mesa
    }
}
