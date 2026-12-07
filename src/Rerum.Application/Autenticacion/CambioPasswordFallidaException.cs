namespace Rerum.Application.Autenticacion;

/// <summary>Motivo interno de un rechazo al cambiar la contraseña.</summary>
public enum MotivoFalloCambioPassword
{
    /// <summary>La contraseña actual no coincide con la almacenada.</summary>
    PasswordActualIncorrecta,

    /// <summary>La contraseña nueva no cumple la política mínima.</summary>
    PasswordNoCumplePolitica,

    /// <summary>La contraseña nueva es igual a la actual.</summary>
    PasswordReutilizada,

    /// <summary>La cuenta no existe o está deshabilitada.</summary>
    CuentaNoDisponible
}

/// <summary>Rechazo esperado de un intento de cambio de contraseña.</summary>
public sealed class CambioPasswordFallidaException : Exception
{
    public CambioPasswordFallidaException()
    {
    }

    public CambioPasswordFallidaException(string message)
        : base(message)
    {
    }

    public CambioPasswordFallidaException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CambioPasswordFallidaException(MotivoFalloCambioPassword motivo, string message)
        : base(message)
        => Motivo = motivo;

    public MotivoFalloCambioPassword Motivo { get; }
}
