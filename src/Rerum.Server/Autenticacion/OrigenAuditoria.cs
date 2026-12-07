namespace Rerum.Server.Autenticacion;

internal static class OrigenAuditoria
{
    public static string? AcotarEquipo(string valor)
        => string.IsNullOrWhiteSpace(valor) ? null : "Cliente HTTP";
}
