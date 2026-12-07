using Microsoft.AspNetCore.Builder;
using Rerum.Application.Abstractions;
using Rerum.Contracts.Comun;

namespace Rerum.Server.Autorizacion;

/// <summary>Bloquea solicitudes de escritura de cuentas marcadas como solo lectura.</summary>
public static class MiddlewareSoloLectura
{
    private static readonly string[] RutasAutenticacionPermitidas =
    [
        "/auth/login",
        "/auth/logout",
        "/auth/change-password"
    ];

    public static void UsarSoloLectura(this IApplicationBuilder aplicacion)
    {
        ArgumentNullException.ThrowIfNull(aplicacion);

        aplicacion.Use(async (contexto, siguiente) =>
        {
            IContextoUsuario? contextoUsuario = contexto.RequestServices
                .GetService(typeof(IContextoUsuario)) as IContextoUsuario;

            if (contextoUsuario?.Usuario is { Activo: true, SoloLectura: true }
                && EsEscritura(contexto.Request.Method)
                && !EsRutaAutenticacionPermitida(contexto.Request.Path))
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
                await contexto.Response.WriteAsJsonAsync(new RespuestaError
                {
                    Codigo = "solo_lectura",
                    Mensaje = "La cuenta está en modo de solo lectura y no puede modificar datos."
                }).ConfigureAwait(false);
                return;
            }

            await siguiente().ConfigureAwait(false);
        });
    }

    private static bool EsEscritura(string metodo)
        => !HttpMethods.IsGet(metodo)
            && !HttpMethods.IsHead(metodo)
            && !HttpMethods.IsOptions(metodo);

    private static bool EsRutaAutenticacionPermitida(PathString ruta)
        => RutasAutenticacionPermitidas.Any(permitida =>
            ruta.Equals(new PathString(permitida), StringComparison.OrdinalIgnoreCase));
}
