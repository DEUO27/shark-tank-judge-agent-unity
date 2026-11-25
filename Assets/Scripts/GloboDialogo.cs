using TMPro;
using UnityEngine;

// Globo con las preguntas de los jueces y las respuestas del emprendedor.
public class GloboDialogo : MonoBehaviour
{
    public string emisor = "Juez financiero";
    [TextArea] public string texto = "¿Cuál es tu margen por cada unidad vendida y cuánto te cuesta conseguir un cliente?";

    public TMP_Text textoEmisor;
    public TMP_Text textoMensaje;

    void Start() { aparecer(emisor, texto); }

    public void aparecer(string nuevoEmisor, string nuevoTexto)
    {
        emisor = nuevoEmisor;
        texto = nuevoTexto;
        if (textoEmisor != null) textoEmisor.text = emisor;
        if (textoMensaje != null) textoMensaje.text = texto;
        gameObject.SetActive(true);
    }
}
