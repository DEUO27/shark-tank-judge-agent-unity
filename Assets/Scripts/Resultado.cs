using TMPro;
using UnityEngine;

public enum TipoResultado { gana, pierde, sin_decision }

// Letrero final: gana si al menos un juez invirtió, pierde si todos se retiraron.
// Sin decisión si se acabaron las rondas sin que nadie invirtiera.
public class Resultado : MonoBehaviour
{
    public TipoResultado tipo = TipoResultado.gana;
    public TMP_Text textoResultado;

    public void mostrar()
    {
        if (textoResultado != null)
        {
            textoResultado.text = tipo == TipoResultado.gana ? "¡GANA!"
                                : tipo == TipoResultado.pierde ? "PIERDE" : "SIN DECISIÓN";
            textoResultado.color = tipo == TipoResultado.gana ? new Color32(70, 220, 120, 255)
                                 : tipo == TipoResultado.pierde ? new Color32(255, 80, 90, 255) : new Color32(255, 200, 60, 255);
        }
        gameObject.SetActive(true);
    }
}
