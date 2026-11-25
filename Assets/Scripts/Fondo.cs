using UnityEngine;

// Fondo oscuro de la sala con luces de colores.
public class Fondo : MonoBehaviour
{
    public string tipo = "Sala de TV";
    public Color[] colorLuces = { Color.cyan, Color.magenta, new Color(1f, 0.6f, 0f) };
    public Light[] luces;

    void Start()
    {
        for (int i = 0; i < luces.Length && i < colorLuces.Length; i++)
            if (luces[i] != null) luces[i].color = colorLuces[i];
    }
}
