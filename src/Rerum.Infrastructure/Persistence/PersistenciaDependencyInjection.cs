using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Infrastructure.Persistence.Repositorios;

namespace Rerum.Infrastructure.Persistence;

/// <summary>Registro de la capa de persistencia en el contenedor de dependencias.</summary>
public static class PersistenciaDependencyInjection
{
    public static IServiceCollection AgregarPersistencia(
        this IServiceCollection servicios,
        string cadenaConexion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentException.ThrowIfNullOrWhiteSpace(cadenaConexion);

        servicios.AddScoped<ContextoAuditoria>();
        servicios.AddScoped<IContextoAuditoria>(
            proveedor => proveedor.GetRequiredService<ContextoAuditoria>());
        servicios.AddScoped<InterceptorAuditoria>();

        servicios.AddDbContext<RerumDbContext>((proveedor, opciones) =>
        {
            opciones.UseNpgsql(cadenaConexion);
            opciones.AddInterceptors(proveedor.GetRequiredService<InterceptorAuditoria>());
        });

        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        servicios.AddScoped<IConsultaAuditoria, AuditoriaRepositorio>();

        return servicios;
    }
}
