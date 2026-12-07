namespace Rerum.Server.Autenticacion;

internal static class OrigenAuditoria
{
    public static string AcotarEquipo(string valor)
        => new(valor.Where(caracter => !char.IsControl(caracter)).Take(100).ToArray());
}
