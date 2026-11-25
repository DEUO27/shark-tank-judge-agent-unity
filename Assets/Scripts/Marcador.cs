using TMPro;
using UnityEngine;

// Marcador con la ronda actual y los jueces que siguen en la mesa.
public class Marcador : MonoBehaviour
{
    public int ronda = 1;
    public int juecesActivos = 3;
    public TMP_Text textoRonda;
    public TMP_Text textoJueces;

    void Start() { actualizar(); }

    public void actualizar()
    {
        if (textoRonda != null) textoRonda.text = "Ronda " + ronda;
        if (textoJueces != null) textoJueces.text = "Jueces activos: " + juecesActivos;
    }
}
