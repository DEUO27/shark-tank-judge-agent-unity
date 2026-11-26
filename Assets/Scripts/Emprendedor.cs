using UnityEngine;

// Agente Emprendedor: presenta la idea y responde las preguntas de los jueces.
// Lo que dice se muestra en la caja de diálogo (DialogoNovela) desde RondaManager.
public class Emprendedor : MonoBehaviour
{
    public string nombre = "Emprendedor";
    public Vector3 posicion => transform.position;
}
