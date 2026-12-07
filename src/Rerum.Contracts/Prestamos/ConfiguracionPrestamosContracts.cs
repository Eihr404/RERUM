namespace Rerum.Contracts.Prestamos;

public sealed record HoraLimitePrestamoDto
{
    public string Hora { get; init; } = string.Empty;
}

public sealed record CambiarHoraLimitePrestamoRequest
{
    public string Hora { get; init; } = string.Empty;
}
