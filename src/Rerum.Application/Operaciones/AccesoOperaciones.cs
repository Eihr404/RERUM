using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Operaciones;

internal static class AccesoOperaciones
{
    public static Usuario Lectura(IContextoUsuario identidad)
    {
        if (identidad.Usuario is not { Activo: true } usuario
            || (usuario.Rol != RolUsuario.Admin && usuario.Rol != RolUsuario.Asistente))
        {
            throw new AccesoOperacionDenegadoException(
                "Se requiere una cuenta activa de Administrador o Asistente.");
        }

        return usuario;
    }

    public static Usuario Escritura(IContextoUsuario identidad)
    {
        Usuario usuario = Lectura(identidad);
        if (usuario.SoloLectura)
        {
            throw new AccesoOperacionDenegadoException(
                "La cuenta está en modo de solo lectura y no puede modificar datos.");
        }

        return usuario;
    }

    public static Usuario Administrador(IContextoUsuario identidad)
    {
        Usuario usuario = Escritura(identidad);
        if (usuario.Rol != RolUsuario.Admin)
        {
            throw new AccesoOperacionDenegadoException(
                "Solo un Administrador activo con permisos de escritura puede realizar esta operación.");
        }

        return usuario;
    }

    public static string Obligatorio(string? valor, string campo, int maximo)
    {
        string limpio = valor?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            throw new ArgumentException($"El campo {campo} es obligatorio.", campo);
        }

        if (limpio.Length > maximo)
        {
            throw new ArgumentException($"El campo {campo} admite hasta {maximo} caracteres.", campo);
        }

        return limpio;
    }

    public static string? Opcional(string? valor, string campo, int maximo)
    {
        string? limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            return null;
        }

        if (limpio.Length > maximo)
        {
            throw new ArgumentException($"El campo {campo} admite hasta {maximo} caracteres.", campo);
        }

        return limpio;
    }

    public static string Codigo(string? valor)
    {
        string limpio = valor?.Trim().ToUpperInvariant() ?? string.Empty;
        if (limpio.Length == 0)
        {
            throw new ArgumentException("El código de barras es obligatorio.", nameof(valor));
        }

        if (limpio.Length > 50)
        {
            throw new ArgumentException("El código de barras admite hasta 50 caracteres.", nameof(valor));
        }

        return limpio;
    }
}
