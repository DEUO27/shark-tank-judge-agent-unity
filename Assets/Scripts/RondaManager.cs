using UnityEngine;

// Controla la ronda y el turno. La lógica real llega del Servicio en la semana 4.
public class RondaManager : MonoBehaviour
{
    public int ronda = 1;
    public int turno = 0;
    public bool terminada = false;

    public Juez[] jueces;
    public Marcador marcador;
    public Resultado resultado;

    public void actualizar()
    {
        int activos = 0;
        foreach (Juez j in jueces)
            if (j != null && j.estado != EstadoJuez.invirtio && j.estado != EstadoJuez.retirado) activos++;

        if (marcador != null)
        {
            marcador.ronda = ronda;
            marcador.juecesActivos = activos;
            marcador.actualizar();
        }
        if (activos == 0) terminar();
    }

    public void terminar()
    {
        terminada = true;
        bool alguienInvirtio = false;
        foreach (Juez j in jueces)
            if (j != null && j.estado == EstadoJuez.invirtio) alguienInvirtio = true;

        if (resultado != null)
        {
            resultado.tipo = alguienInvirtio ? TipoResultado.gana : TipoResultado.pierde;
            resultado.mostrar();
        }
    }
}
