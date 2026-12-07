using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Aprobaciones;

namespace Rerum.Server.Autorizacion;

/// <summary>Registra políticas y servicios transversales de autorización.</summary>
public static class AutorizacionDependencyInjection
{
    public static IServiceCollection AgregarAutorizacionRerum(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);

        servicios.AddAuthorization(PoliticasRerum.Configurar);
        servicios.AddScoped<IAprobacionesService>(proveedor => ActivatorUtilities.CreateInstance<AprobacionesService>(proveedor));

        return servicios;
    }
}
