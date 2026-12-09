using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;

namespace Rerum.Server.Autorizacion;

/// <summary>Políticas del servidor para roles y capacidades de RERUM.</summary>
public static class PoliticasRerum
{
    public const string Administrador = "Administrador";
    public const string Asistente = "Asistente";
    public const string PuedeEscribir = "PuedeEscribir";
    public const string PuedeSolicitarOperacion = "PuedeSolicitarOperacion";
    public const string PuedeAprobar = "PuedeAprobar";
    public const string PuedeCrearProducto = "PuedeCrearProducto";
    public const string PuedeComprar = "PuedeComprar";
    public const string PuedeDarBaja = "PuedeDarBaja";
    public const string PuedeGestionarUsuarios = "PuedeGestionarUsuarios";
    public const string PuedeConsultarAuditoria = "PuedeConsultarAuditoria";
    public const string PuedeGestionarCatalogos = "PuedeGestionarCatalogos";
    public const string PuedeGestionarProveedores = "PuedeGestionarProveedores";
    public const string PuedeGestionarRespaldos = "PuedeGestionarRespaldos";
    public const string PuedeImportar = "PuedeImportar";
    public const string PuedeCambiarHoraLimite = "PuedeCambiarHoraLimite";

    public static void Configurar(AuthorizationOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);

        opciones.AddPolicy(Administrador, politica => politica
            .RequireAuthenticatedUser()
            .RequireRole("r_admin"));

        opciones.AddPolicy(Asistente, politica => politica
            .RequireAuthenticatedUser()
            .RequireRole("r_asistente"));

        opciones.AddPolicy(PuedeEscribir, politica => politica
            .RequireAuthenticatedUser()
            .RequireAssertion(UsuarioPuedeEscribir));

        opciones.AddPolicy(PuedeSolicitarOperacion, politica => politica
            .RequireAuthenticatedUser()
            .RequireRole("r_admin", "r_asistente")
            .RequireAssertion(UsuarioPuedeEscribir));

        opciones.AddPolicy(PuedeAprobar, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeCrearProducto, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeComprar, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeDarBaja, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeGestionarUsuarios, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeConsultarAuditoria, politica => politica.RequireAuthenticatedUser()
            .RequireRole("r_admin").RequireAssertion(contexto => UsuarioEnPeticion(contexto) is { Activo: true }));
        opciones.AddPolicy(PuedeGestionarCatalogos, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeGestionarProveedores, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeGestionarRespaldos, politica => AgregarAdministradorConEscritura(politica));
        opciones.AddPolicy(PuedeImportar, politica => AgregarAdministradorConEscritura(politica));

        opciones.AddPolicy(PuedeCambiarHoraLimite, politica => politica
            .RequireAuthenticatedUser()
            .RequireRole("r_admin")
            .RequireAssertion(contexto => UsuarioEnPeticion(contexto) is
            { Activo: true, EsPresidente: true, SoloLectura: false, DebeCambiarPassword: false }));
    }

    private static void AgregarAdministradorConEscritura(AuthorizationPolicyBuilder politica)
    {
        politica.RequireAuthenticatedUser()
            .RequireRole("r_admin")
            .RequireAssertion(UsuarioPuedeEscribir);
    }

    private static bool UsuarioPuedeEscribir(AuthorizationHandlerContext contexto)
        => UsuarioEnPeticion(contexto) is { Activo: true, SoloLectura: false };

    private static Usuario? UsuarioEnPeticion(AuthorizationHandlerContext contexto)
    {
        if (contexto.Resource is not HttpContext http)
        {
            return null;
        }

        return http.RequestServices.GetService(typeof(IContextoUsuario)) is IContextoUsuario identidad
            ? identidad.Usuario
            : null;
    }
}
