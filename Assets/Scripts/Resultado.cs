using TMPro;
using UnityEngine;

public enum TipoResultado { gana, pierde }

// Letrero final: gana si al menos un juez invirtió, pierde si todos se retiraron.
public class Resultado : MonoBehaviour
{
    public TipoResultado tipo = TipoResultado.gana;
    public TMP_Text textoResultado;

    public void mostrar()
    {
        if (textoResultado != null)
            textoResultado.text = tipo == TipoResultado.gana ? "¡GANA!" : "PIERDE";
        gameObject.SetActive(true);
    }
}
