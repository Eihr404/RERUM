namespace Rerum.Application.Aprobaciones;

public sealed class SolicitudAprobacionNoEncontradaException : Exception
{
    public SolicitudAprobacionNoEncontradaException()
        : base("No se encontró la solicitud de aprobación indicada.")
    {
    }
}
