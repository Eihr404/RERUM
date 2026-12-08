using Rerum.Application.Abstractions;
using Rerum.Application.Seguridad;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Usuarios;

public sealed class UsuariosAdministracionService : IUsuariosAdministracionService
{
    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;
    private readonly IServicioPassword _passwords;
    private readonly TimeProvider _reloj;

    public UsuariosAdministracionService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        IServicioPassword passwords,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidad = unidad;
        _identidad = identidad;
        _passwords = passwords;
        _reloj = reloj;
    }

    public async Task<IReadOnlyList<UsuarioAdministrado>> ListarAsync(
        FiltroUsuarios filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        ValidarAdministrador();

        string? nombre = NormalizarOpcional(filtro.Nombre);
        RolUsuario? rol = filtro.Rol switch
        {
            null or "" => null,
            "r_admin" => RolUsuario.Admin,
            "r_asistente" => RolUsuario.Asistente,
            _ => throw new ArgumentException("El rol debe ser r_admin o r_asistente.", nameof(filtro))
        };

        IReadOnlyList<Usuario> usuarios = await _unidad.Usuarios.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        return usuarios
            .Where(usuario => nombre is null
                || usuario.Nombres.Contains(nombre, StringComparison.CurrentCultureIgnoreCase))
            .Where(usuario => rol is null || usuario.Rol == rol)
            .Where(usuario => filtro.Activo is null || usuario.Activo == filtro.Activo)
            .OrderBy(usuario => usuario.Nombres, StringComparer.CurrentCultureIgnoreCase)
            .Select(Mapear)
            .ToArray();
    }

    public async Task<UsuarioAdministrado> ObtenerAsync(
        int idUsuario,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuario);
        ValidarAdministrador();

        Usuario usuario = await _unidad.Usuarios.ObtenerPorIdAsync(idUsuario, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new UsuarioAdministracionNoEncontradoException(idUsuario);
        return Mapear(usuario);
    }

    public async Task<UsuarioAdministrado> CrearAsync(
        CrearUsuario solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ValidarAdministrador();

        Usuario? creado = null;
        await EjecutarCambioAsync(async () =>
        {
            string cedula = NormalizarObligatorio(solicitud.Cedula, "cédula", 13);
            string username = NormalizarObligatorio(solicitud.Username, "username", 50).ToLowerInvariant();
            string nombres = NormalizarObligatorio(solicitud.Nombres, "nombres", 100);
            string telefono = NormalizarOpcional(solicitud.Telefono) ?? string.Empty;
            string cargo = NormalizarOpcional(solicitud.Cargo) ?? string.Empty;
            RolUsuario rol = ParsearRol(solicitud.Rol);

            await ValidarUnicidadAsync(cedula, username, cancellationToken).ConfigureAwait(false);
            _passwords.ValidarPolitica(solicitud.PasswordTemporal);

            creado = new Usuario
            {
                Cedula = cedula,
                Nombres = nombres,
                Telefono = Limitar(telefono, 20, "teléfono"),
                Cargo = Limitar(cargo, 50, "cargo"),
                Rol = rol,
                Username = username,
                PasswordHash = _passwords.Generar(solicitud.PasswordTemporal),
                Activo = true,
                DebeCambiarPassword = true,
                SoloLectura = false
            };

            if (solicitud.EsPresidente && rol != RolUsuario.Admin)
            {
                throw new ReglaAdministracionUsuariosException(
                    "Solo una cuenta Administrador puede ser presidente.");
            }

            await _unidad.Usuarios.AgregarAsync(creado, cancellationToken).ConfigureAwait(false);
            IReadOnlyList<Usuario> cuentas = await _unidad.Usuarios.ListarAsync(cancellationToken)
                .ConfigureAwait(false);

            if (solicitud.EsPresidente)
            {
                await EstablecerPresidenteAsync(cuentas, creado, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await AsegurarPresidenteActivoAsync(cuentas, cancellationToken).ConfigureAwait(false);
            }

            creado.Validar();
        }, cancellationToken).ConfigureAwait(false);

        return Mapear(creado!);
    }

    public async Task<UsuarioAdministrado> ActualizarAsync(
        int idUsuario,
        ActualizarUsuario solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuario);
        ArgumentNullException.ThrowIfNull(solicitud);
        ValidarAdministrador();

        Usuario? actualizado = null;
        await EjecutarCambioAsync(async () =>
        {
            actualizado = await _unidad.Usuarios.ObtenerPorIdAsync(idUsuario, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new UsuarioAdministracionNoEncontradoException(idUsuario);

            IReadOnlyList<Usuario> cuentas = await _unidad.Usuarios.ListarAsync(cancellationToken)
                .ConfigureAwait(false);

            if (actualizado.Rol == RolUsuario.Admin
                && actualizado.Activo
                && !solicitud.Activo
                && cuentas.Count(cuenta => cuenta.Rol == RolUsuario.Admin && cuenta.Activo) <= 1)
            {
                throw new ReglaAdministracionUsuariosException(
                    "No se puede desactivar al último Administrador activo.");
            }

            if (actualizado.Rol == RolUsuario.Admin && actualizado.EsPresidente && !solicitud.Activo)
            {
                Usuario? reemplazo = cuentas
                    .Where(cuenta => cuenta.Id != idUsuario && cuenta.Rol == RolUsuario.Admin && cuenta.Activo)
                    .OrderBy(cuenta => cuenta.Id)
                    .FirstOrDefault();
                if (reemplazo is null)
                {
                    throw new ReglaAdministracionUsuariosException(
                        "Asigne otro Administrador activo como presidente antes de desactivar esta cuenta.");
                }

                await EstablecerPresidenteAsync(cuentas, reemplazo, cancellationToken).ConfigureAwait(false);
            }

            if (solicitud.EsPresidente == true)
            {
                if (actualizado.Rol != RolUsuario.Admin || !solicitud.Activo)
                {
                    throw new ReglaAdministracionUsuariosException(
                        "El presidente debe ser una cuenta Administrador activa.");
                }

                await EstablecerPresidenteAsync(cuentas, actualizado, cancellationToken).ConfigureAwait(false);
            }
            else if (solicitud.EsPresidente == false && actualizado.EsPresidente)
            {
                Usuario? reemplazo = cuentas
                    .Where(cuenta => cuenta.Id != idUsuario && cuenta.Rol == RolUsuario.Admin && cuenta.Activo)
                    .OrderBy(cuenta => cuenta.Id)
                    .FirstOrDefault();
                if (reemplazo is null)
                {
                    throw new ReglaAdministracionUsuariosException(
                        "Debe quedar un Administrador activo como presidente.");
                }

                await EstablecerPresidenteAsync(cuentas, reemplazo, cancellationToken).ConfigureAwait(false);
            }

            if (actualizado.Rol == RolUsuario.Asistente && solicitud.SoloLectura == false)
            {
                actualizado.SoloLectura = false;
            }
            else if (actualizado.Rol == RolUsuario.Asistente)
            {
                actualizado.SoloLectura = solicitud.SoloLectura;
            }
            else if (solicitud.SoloLectura)
            {
                throw new ReglaAdministracionUsuariosException(
                    "El modo solo lectura solo se aplica a cuentas Asistente.");
            }

            actualizado.Nombres = NormalizarObligatorio(solicitud.Nombres, "nombres", 100);
            actualizado.Telefono = Limitar(NormalizarOpcional(solicitud.Telefono) ?? string.Empty, 20, "teléfono");
            actualizado.Cargo = Limitar(NormalizarOpcional(solicitud.Cargo) ?? string.Empty, 50, "cargo");

            if (actualizado.Activo && !solicitud.Activo)
            {
                await RevocarSesionesAsync(idUsuario, cancellationToken).ConfigureAwait(false);
            }

            actualizado.Activo = solicitud.Activo;
            actualizado.Validar();
            _unidad.Usuarios.Actualizar(actualizado);
            await AsegurarPresidenteActivoAsync(cuentas, cancellationToken).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

        return Mapear(actualizado!);
    }

    public async Task RestablecerPasswordAsync(
        int idUsuario,
        string passwordTemporal,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuario);
        ValidarAdministrador();

        await EjecutarCambioAsync(async () =>
        {
            Usuario usuario = await _unidad.Usuarios.ObtenerPorIdAsync(idUsuario, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new UsuarioAdministracionNoEncontradoException(idUsuario);

            _passwords.ValidarPolitica(passwordTemporal);
            usuario.PasswordHash = _passwords.Generar(passwordTemporal);
            usuario.DebeCambiarPassword = true;
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHasta = null;
            _unidad.Usuarios.Actualizar(usuario);
            await RevocarSesionesAsync(idUsuario, cancellationToken).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task EjecutarCambioAsync(Func<Task> cambio, CancellationToken cancellationToken)
    {
        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            ValidarAdministrador();
            int idActor = _identidad.Usuario!.Id;
            Usuario? actorVigente = await _unidad.Usuarios.ObtenerVigenteAsync(idActor, cancellationToken).ConfigureAwait(false);
            if (actorVigente is not { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false, DebeCambiarPassword: false })
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Los permisos de la cuenta cambiaron.");
            }

            await cambio().ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task ValidarUnicidadAsync(
        string cedula,
        string username,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Usuario> cuentas = await _unidad.Usuarios.ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        bool cedulaExiste = cuentas.Any(usuario => usuario.Cedula == cedula);
        if (cedulaExiste)
        {
            throw new UsuarioAdministracionDuplicadoException("cédula");
        }

        bool usernameExiste = cuentas.Any(
            usuario => string.Equals(usuario.Username, username, StringComparison.OrdinalIgnoreCase));
        if (usernameExiste)
        {
            throw new UsuarioAdministracionDuplicadoException("username");
        }

    }

    private async Task RevocarSesionesAsync(int idUsuario, CancellationToken cancellationToken)
    {
        DateTimeOffset ahora = _reloj.GetUtcNow();
        int revocadas = await _unidad.Sesiones.RevocarActivasAsync(idUsuario, ahora, cancellationToken).ConfigureAwait(false);
        if (revocadas > 0)
        {
            await _unidad.Auditoria.AgregarAsync(new Auditoria
            {
                IdUsuario = _identidad.Usuario!.Id,
                Accion = "SESION_REVOCADA",
                Entidad = "ADMINISTRACION",
                IdEntidad = idUsuario.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DatosDespues = System.Text.Json.JsonSerializer.Serialize(new { sesionesRevocadas = revocadas }),
                FechaHora = ahora
            }, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task EstablecerPresidenteAsync(
        IReadOnlyList<Usuario> cuentas,
        Usuario nuevoPresidente,
        CancellationToken cancellationToken)
    {
        bool liberarDesignacion = cuentas.Any(
            cuenta => cuenta.EsPresidente && !ReferenceEquals(cuenta, nuevoPresidente));
        foreach (Usuario cuenta in cuentas)
        {
            if (!ReferenceEquals(cuenta, nuevoPresidente))
            {
                cuenta.EsPresidente = false;
            }
        }

        // El índice parcial es inmediato. Liberar la fila anterior antes de
        // asignar la nueva evita depender del orden de UPDATE de EF Core.
        if (liberarDesignacion)
        {
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
        }

        nuevoPresidente.EsPresidente = true;
    }

    private async Task AsegurarPresidenteActivoAsync(
        IReadOnlyList<Usuario> cuentas,
        CancellationToken cancellationToken)
    {
        Usuario? presidenteActivo = cuentas.FirstOrDefault(
            cuenta => cuenta.EsPresidente && cuenta.Activo && cuenta.Rol == RolUsuario.Admin);

        if (presidenteActivo is null)
        {
            Usuario? electo = cuentas
                .Where(cuenta => cuenta.Activo && cuenta.Rol == RolUsuario.Admin)
                .OrderBy(cuenta => cuenta.Id)
                .FirstOrDefault();
            if (electo is not null)
            {
                await EstablecerPresidenteAsync(cuentas, electo, cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            foreach (Usuario cuenta in cuentas.Where(cuenta => cuenta.EsPresidente && cuenta != presidenteActivo))
            {
                cuenta.EsPresidente = false;
            }
        }
    }

    private static UsuarioAdministrado Mapear(Usuario usuario)
        => new(
            usuario.Id,
            usuario.Cedula,
            usuario.Nombres,
            usuario.Telefono,
            usuario.Cargo,
            usuario.Rol,
            usuario.Username,
            usuario.Activo,
            usuario.DebeCambiarPassword,
            usuario.EsPresidente,
            usuario.SoloLectura,
            usuario.UltimoAcceso);

    private static RolUsuario ParsearRol(string? rol)
        => rol?.Trim() switch
        {
            "r_admin" => RolUsuario.Admin,
            "r_asistente" => RolUsuario.Asistente,
            _ => throw new ArgumentException("El rol debe ser r_admin o r_asistente.", nameof(rol))
        };

    private void ValidarAdministrador()
    {
        if (_identidad.Usuario is not
            { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false })
        {
            throw new ReglaAdministracionUsuariosException(
                "Solo un Administrador activo con permisos de escritura puede gestionar usuarios.");
        }
    }

    private static string? NormalizarOpcional(string? valor)
    {
        string? limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }

    private static string NormalizarObligatorio(string? valor, string campo, int maximo)
    {
        string limpio = valor?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            throw new ArgumentException($"El campo {campo} es obligatorio.", campo);
        }

        return Limitar(limpio, maximo, campo);
    }

    private static string Limitar(string valor, int maximo, string campo)
    {
        if (valor.Length > maximo)
        {
            throw new ArgumentException($"El campo {campo} admite hasta {maximo} caracteres.", campo);
        }

        return valor;
    }
}
