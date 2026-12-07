using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Trabajadores;
using Rerum.Application.Usuarios;

namespace Rerum.Server.Autorizacion;

/// <summary>Registra políticas y servicios transversales de autorización.</summary>
public static class AutorizacionDependencyInjection
{
    public static IServiceCollection AgregarAutorizacionRerum(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);

        servicios.AddAuthorization(PoliticasRerum.Configurar);
        servicios.AddScoped<IAprobacionesService, AprobacionesService>();
        servicios.AddScoped<IUsuariosAdministracionService, UsuariosAdministracionService>();
        servicios.AddScoped<ITrabajadoresService, TrabajadoresService>();

        return servicios;
    }
}
