using UnityEngine;

// Agente Emprendedor: presenta la idea y responde las preguntas de los jueces.
public class Emprendedor : MonoBehaviour
{
    public string nombre = "Emprendedor";
    public Vector3 posicion => transform.position;
    public GloboDialogo globo;

    public void presentar(string idea)
    {
        if (globo != null) globo.aparecer(nombre, idea);
    }

    public void responder(string pregunta)
    {
        // Semana 4: la respuesta llega del Servicio. Por ahora, texto de ejemplo.
        if (globo != null) globo.aparecer(nombre, "Respuesta de ejemplo a: " + pregunta);
    }
}
