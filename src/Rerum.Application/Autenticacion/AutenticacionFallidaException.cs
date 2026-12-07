namespace Rerum.Application.Autenticacion;

/// <summary>Motivo interno de un rechazo de inicio de sesión.</summary>
public enum MotivoFalloAutenticacion
{
    /// <summary>Usuario o contraseña incorrectos, o cuenta inactiva.</summary>
    CredencialesInvalidas,

    /// <summary>La cuenta superó los intentos permitidos y sigue bloqueada.</summary>
    CuentaBloqueada,

    /// <summary>La cuenta existe pero está deshabilitada.</summary>
    CuentaInactiva,

    /// <summary>El usuario ya tiene una sesión activa y no se cierra automáticamente.</summary>
    SesionActiva
}

/// <summary>Rechazo esperado de un intento de inicio de sesión.</summary>
public sealed class AutenticacionFallidaException : Exception
{
    public AutenticacionFallidaException()
    {
    }

    public AutenticacionFallidaException(string message)
        : base(message)
    {
    }

    public AutenticacionFallidaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public AutenticacionFallidaException(MotivoFalloAutenticacion motivo, string message)
        : base(message)
        => Motivo = motivo;

    public MotivoFalloAutenticacion Motivo { get; }
}
