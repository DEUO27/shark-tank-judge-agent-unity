using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Botón del menú de inicio: al pasar el mouse o elegirlo con el teclado crece un poco,
// se enciende su borde y aparece la flecha ▶ a la izquierda.
public class BotonMenu : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    public Graphic foco;
    public TMP_Text marca;

    bool elegido, encima;
    float k;

    void OnEnable() { k = 0f; aplicar(); }
    void OnDisable() { elegido = encima = false; }

    void Update()
    {
        var b = GetComponent<Selectable>();
        bool activo = (elegido || encima) && (b == null || b.IsInteractable());
        k = Mathf.MoveTowards(k, activo ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        aplicar();
    }

    void aplicar()
    {
        float s = Mathf.SmoothStep(0f, 1f, k);
        transform.localScale = Vector3.one * (1f + 0.04f * s);
        if (foco != null) { var c = foco.color; c.a = s; foco.color = c; }
        if (marca != null) marca.alpha = s;
    }

    public void OnSelect(BaseEventData e) { elegido = true; }
    public void OnDeselect(BaseEventData e) { elegido = false; }

    // Con el mouse encima también queda elegido, así el teclado sigue desde ahí.
    public void OnPointerEnter(PointerEventData e)
    {
        encima = true;
        var b = GetComponent<Selectable>();
        if (EventSystem.current != null && b != null && b.IsInteractable()) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerExit(PointerEventData e) { encima = false; }
}
