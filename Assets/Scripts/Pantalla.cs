using TMPro;
using UnityEngine;

// Pantalla grande con la idea de negocio.
public class Pantalla : MonoBehaviour
{
    public string nombre = "EcoTrack";
    public string descripcion = "Sistema de energía para casas que usa IA para optimizar el consumo";
    public string mercado = "Dueños de casa y pequeños negocios que cuidan el ambiente";
    public string traccion = "500 usuarios beta y 50,000 dólares en preventas";
    public string inversionSolicitada = "300,000 dólares";

    public TMP_Text textoNombre;
    public TMP_Text textoDetalle;

    void Start() { mostrar(); }

    public void mostrar()
    {
        if (textoNombre != null) textoNombre.text = nombre;
        if (textoDetalle != null)
            textoDetalle.text =
                "<b>Descripción:</b> " + descripcion + "\n" +
                "<b>Mercado:</b> " + mercado + "\n" +
                "<b>Tracción:</b> " + traccion + "\n" +
                "<b>Inversión solicitada:</b> " + inversionSolicitada;
    }
}
