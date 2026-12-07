using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Rerum.Infrastructure.Persistence;

/// <summary>
/// Fábrica usada por las herramientas de EF Core. La cadena real nunca se
/// guarda en el repositorio: se toma de la variable RERUM_CONNECTION.
/// </summary>
public sealed class RerumDbContextFactory : IDesignTimeDbContextFactory<RerumDbContext>
{
    private const string CadenaRespaldo =
        "Host=localhost;Port=5432;Database=rerum;Username=postgres";

    public RerumDbContext CreateDbContext(string[] args)
    {
        string? cadena = Environment.GetEnvironmentVariable("RERUM_CONNECTION");

        if (string.IsNullOrWhiteSpace(cadena))
        {
            cadena = CadenaRespaldo;
        }

        DbContextOptionsBuilder<RerumDbContext> opciones = new();
        opciones.UseNpgsql(cadena);

        return new RerumDbContext(opciones.Options);
    }
}
