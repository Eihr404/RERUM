namespace Rerum.Domain.Comun;

/// <summary>Error de una regla de negocio que debe mostrarse al usuario.</summary>
public sealed class ReglaNegocioException : Exception
{
    public ReglaNegocioException()
    {
    }

    public ReglaNegocioException(string message)
        : base(message)
    {
    }

    public ReglaNegocioException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
