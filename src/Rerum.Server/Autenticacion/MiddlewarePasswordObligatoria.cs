using Rerum.Application.Abstractions;
using Rerum.Contracts.Comun;

namespace Rerum.Server.Autenticacion;

/// <summary>
/// Impide que una cuenta con <c>DEBE_CAMBIAR_PASSWORD</c> use el resto de la
/// API. Solo permite consultar la identidad, cerrar la sesión y cambiar la
/// contraseña.
/// </summary>
public static class MiddlewarePasswordObligatoria
{
    private static readonly string[] RutasPermitidas =
    [
        "/auth/login",
        "/auth/logout",
        "/auth/me",
        "/auth/change-password",
        "/health",
        "/health/ready"
    ];

    public static void UsarPasswordObligatoria(IApplicationBuilder aplicacion)
    {
        ArgumentNullException.ThrowIfNull(aplicacion);

        aplicacion.Use(async (contexto, siguiente) =>
        {
            IContextoUsuario? usuario = contexto.RequestServices
                .GetService(typeof(IContextoUsuario)) as IContextoUsuario;

            if (usuario?.Usuario is { DebeCambiarPassword: true }
                && !EsRutaPermitida(contexto.Request.Path))
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;

                await contexto.Response.WriteAsJsonAsync(new RespuestaError
                {
                    Codigo = "cambio_password_requerido",
                    Mensaje = "Debe cambiar la contraseña antes de continuar."
                }).ConfigureAwait(false);

                return;
            }

            await siguiente().ConfigureAwait(false);
        });
    }

    private static bool EsRutaPermitida(PathString ruta)
        => RutasPermitidas.Any(permitida =>
            ruta.Equals(new PathString(permitida), StringComparison.OrdinalIgnoreCase));
}
