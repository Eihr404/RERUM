using Microsoft.AspNetCore.Authentication;
using Rerum.Application.Abstractions;

namespace Rerum.Server.Autenticacion;

/// <summary>Registro del contexto de usuario y del esquema de autenticación web.</summary>
public static class AutenticacionWebDependencyInjection
{
    public static IServiceCollection AgregarAutenticacionWeb(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);

        servicios.AddScoped<IContextoUsuario, ContextoUsuario>();
        servicios.AddAuthentication(ManejadorAutenticacionSesion.Esquema)
            .AddScheme<AuthenticationSchemeOptions, ManejadorAutenticacionSesion>(
                ManejadorAutenticacionSesion.Esquema,
                static _ => { });
        servicios.AddAuthorization();

        return servicios;
    }
}
