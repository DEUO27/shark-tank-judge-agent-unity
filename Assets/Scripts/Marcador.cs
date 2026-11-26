using TMPro;
using UnityEngine;

// Marcador con la ronda actual y los jueces que siguen en la mesa.
public class Marcador : MonoBehaviour
{
    public int ronda = 1;
    public int juecesActivos = 3;
    public int rondasMaximas = 3;   // el protocolo tiene 3 rondas
    public TMP_Text textoRonda;
    public TMP_Text textoJueces;

    void Start()
    {
        // "Ronda 2 de 3" en una sola línea: se achica si no cabe
        if (textoRonda != null)
        {
            textoRonda.textWrappingMode = TextWrappingModes.NoWrap;
            textoRonda.fontSizeMax = textoRonda.fontSize;
            textoRonda.fontSizeMin = 30f;
            textoRonda.enableAutoSizing = true;
        }
        actualizar();
    }

    public void actualizar()
    {
        if (textoRonda != null) textoRonda.text = "Ronda " + ronda + " de " + rondasMaximas;
        if (textoJueces != null) textoJueces.text = "Jueces activos: " + juecesActivos;
    }
}
