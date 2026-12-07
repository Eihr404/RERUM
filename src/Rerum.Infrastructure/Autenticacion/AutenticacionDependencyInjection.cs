using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Autenticacion;
using Rerum.Application.Configuration;
using Rerum.Application.Seguridad;

namespace Rerum.Infrastructure.Autenticacion;

/// <summary>Registro de los servicios de autenticación en el contenedor.</summary>
public static class AutenticacionDependencyInjection
{
    public static IServiceCollection AgregarAutenticacion(
        this IServiceCollection servicios,
        AuthOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(opciones);

        servicios.AddSingleton(opciones);
        servicios.AddSingleton<TimeProvider>(TimeProvider.System);
        servicios.AddSingleton<IServicioPassword, ServicioPassword>();
        servicios.AddSingleton<IGeneradorTokenSesion, GeneradorTokenSesion>();
        servicios.AddScoped<IServicioAutenticacion>(proveedor => ActivatorUtilities.CreateInstance<ServicioAutenticacion>(proveedor));
        servicios.AddScoped<IServicioSesiones>(proveedor => ActivatorUtilities.CreateInstance<ServicioSesiones>(proveedor));

        return servicios;
    }
}
