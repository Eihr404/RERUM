using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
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
    private readonly AuthOptions _opcionesAutenticacion;
    private readonly IContextoAuditoria? _contextoAuditoria;

    public UsuariosAdministracionService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        IServicioPassword passwords,
        TimeProvider reloj,
        AuthOptions? opcionesAutenticacion = null,
        IContextoAuditoria? contextoAuditoria = null)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(passwords);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidad = unidad;
        _identidad = identidad;
        _passwords = passwords;
        _reloj = reloj;
        _opcionesAutenticacion = opcionesAutenticacion ?? new AuthOptions();
        _contextoAuditoria = contextoAuditoria;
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
        if (solicitud.EsPresidente)
        {
            throw new ReglaAdministracionUsuariosException(
                "La designación presidencial no puede asignarse al crear una cuenta mientras la transferencia siga pendiente de decisión.");
        }

        Usuario? creado = null;
        await EjecutarCambioAsync(async () =>
        {
            string cedula = NormalizarObligatorio(solicitud.Cedula, "cédula", 13);
            string username = NormalizarObligatorio(solicitud.Username, "username", 50).ToLowerInvariant();
            string nombres = NormalizarObligatorio(solicitud.Nombres, "nombres", 100);
            string telefono = NormalizarOpcional(solicitud.Telefono) ?? string.Empty;
            string cargo = NormalizarOpcional(solicitud.Cargo) ?? string.Empty;
            RolUsuario rol = ParsearRol(solicitud.Rol);

            Usuario actor = await ObtenerActorVigenteAsync(cancellationToken).ConfigureAwait(false);
            if (rol == RolUsuario.Admin && !actor.EsPresidente)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Solo el presidente activo puede crear administradores.");
            }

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

            await _unidad.Usuarios.AgregarAsync(creado, cancellationToken).ConfigureAwait(false);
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
            Usuario actor = await ObtenerActorVigenteAsync(cancellationToken).ConfigureAwait(false);

            if (actualizado.EsPresidente && actualizado.Id != actor.Id)
            {
                throw new ReglaAdministracionUsuariosException("La cuenta presidencial se administra mediante transferencia de presidencia.");
            }

            if (actualizado.Id == actor.Id)
            {
                if (solicitud.Activo != actualizado.Activo || solicitud.SoloLectura != actualizado.SoloLectura)
                {
                    throw new ReglaAdministracionUsuariosException("Solo se permite editar el perfil propio; el estado y los permisos requieren otra cuenta autorizada.");
                }
            }
            else if (actualizado.Rol == RolUsuario.Admin && !actor.EsPresidente)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Solo el presidente puede modificar cuentas administrativas.");
            }

            if (actualizado.EsPresidente && !solicitud.Activo
                || solicitud.EsPresidente is { } designacion && designacion != actualizado.EsPresidente)
            {
                throw new ReglaAdministracionUsuariosException(
                    "La transferencia presidencial sigue pendiente de decisión y no se puede cambiar desde Usuarios.");
            }

            if (actualizado.Rol == RolUsuario.Admin
                && actualizado.Activo
                && !solicitud.Activo
                && cuentas.Count(cuenta => cuenta.Rol == RolUsuario.Admin && cuenta.Activo) <= 1)
            {
                throw new ReglaAdministracionUsuariosException(
                    "No se puede desactivar al último Administrador activo.");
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

            Usuario actor = await ObtenerActorVigenteAsync(cancellationToken).ConfigureAwait(false);
            if (usuario.EsPresidente || usuario.Id == actor.Id)
            {
                throw new ReglaAdministracionUsuariosException("No se puede restablecer la contraseña presidencial ni la propia desde este flujo.");
            }

            if (usuario.Rol == RolUsuario.Admin && !actor.EsPresidente)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Solo el presidente puede restablecer contraseñas de administradores.");
            }

            _passwords.ValidarPolitica(passwordTemporal);
            usuario.PasswordHash = _passwords.Generar(passwordTemporal);
            usuario.DebeCambiarPassword = true;
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHasta = null;
            _unidad.Usuarios.Actualizar(usuario);
            await RevocarSesionesAsync(idUsuario, cancellationToken).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<UsuarioAdministrado> CambiarRolAsync(
        int idUsuario,
        CambioRolUsuario solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuario);
        ArgumentNullException.ThrowIfNull(solicitud);
        ValidarAdministrador();
        int idActor = _identidad.Usuario!.Id;
        DateTimeOffset ahora = _reloj.GetUtcNow();
        bool passwordIncorrecta = false;
        Usuario? objetivo = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            Usuario actor = await ObtenerActorVigenteAsync(cancellationToken).ConfigureAwait(false);
            if (!actor.EsPresidente)
            {
                throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Solo el presidente activo puede cambiar roles.");
            }
            if (actor.BloqueadoHasta is { } bloqueo && bloqueo > ahora)
            {
                throw new ReglaAdministracionUsuariosException("La cuenta está bloqueada temporalmente.");
            }
            if (!_passwords.Verificar(solicitud.PasswordActual, actor.PasswordHash).EsValida)
            {
                RegistrarIntentoFallido(actor, ahora);
                _unidad.Usuarios.Actualizar(actor);
                await _unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    IdUsuario = actor.Id,
                    Accion = "CAMBIO_ROL_FALLIDO",
                    Entidad = "ADMINISTRACION",
                    IdEntidad = actor.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DatosDespues = System.Text.Json.JsonSerializer.Serialize(new { resultado = "rechazado", motivo = "reautenticacion_fallida" }),
                    FechaHora = ahora,
                    DireccionIp = _contextoAuditoria?.DireccionIp,
                    Equipo = _contextoAuditoria?.Equipo
                }, cancellationToken).ConfigureAwait(false);
                await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
                await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
                passwordIncorrecta = true;
            }
            else
            {
                if (idUsuario == idActor)
                {
                    throw new ReglaAdministracionUsuariosException("El presidente no puede cambiar su propio rol.");
                }

                objetivo = await _unidad.Usuarios.ObtenerPorIdAsync(idUsuario, cancellationToken).ConfigureAwait(false)
                    ?? throw new UsuarioAdministracionNoEncontradoException(idUsuario);
                if (!objetivo.Activo || objetivo.EsPresidente
                    || objetivo.BloqueadoHasta is { } bloqueoObjetivo && bloqueoObjetivo > ahora)
                {
                    throw new ReglaAdministracionUsuariosException("La cuenta debe estar activa, desbloqueada y no ser presidencial.");
                }

                RolUsuario rolAnterior = objetivo.Rol;
                bool soloLecturaAnterior = objetivo.SoloLectura;
                RolUsuario rolNuevo = ParsearRol(solicitud.Rol);
                if (rolAnterior == rolNuevo)
                {
                    throw new ReglaAdministracionUsuariosException("Seleccione un rol distinto al actual.");
                }
                if (rolNuevo == RolUsuario.Admin && solicitud.SoloLectura)
                {
                    throw new ReglaAdministracionUsuariosException("Una cuenta administradora no puede quedar en modo solo lectura.");
                }
                objetivo.Rol = rolNuevo;
                objetivo.SoloLectura = rolNuevo == RolUsuario.Asistente && solicitud.SoloLectura;
                _unidad.Usuarios.Actualizar(objetivo);
                int sesionesRevocadas = await _unidad.Sesiones.RevocarActivasAsync(idUsuario, ahora, cancellationToken).ConfigureAwait(false);
                await _unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    IdUsuario = actor.Id,
                    Accion = "ROL_USUARIO_CAMBIADO",
                    Entidad = "ADMINISTRACION",
                    IdEntidad = idUsuario.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DatosAntes = System.Text.Json.JsonSerializer.Serialize(new { rol = rolAnterior.ACodigo(), soloLectura = soloLecturaAnterior }),
                    DatosDespues = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        rol = rolNuevo.ACodigo(),
                        soloLectura = objetivo.SoloLectura,
                        sesionesRevocadas
                    }),
                    FechaHora = ahora,
                    DireccionIp = _contextoAuditoria?.DireccionIp,
                    Equipo = _contextoAuditoria?.Equipo
                }, cancellationToken).ConfigureAwait(false);
                await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
                await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        if (passwordIncorrecta)
        {
            throw new ConfirmacionPresidencialFallidaException();
        }

        return Mapear(objetivo!);
    }

    public async Task<UsuarioAdministrado> TransferirPresidenciaAsync(
        TransferenciaPresidencia solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(solicitud.IdDestinatario);
        ValidarAdministrador();
        int idActor = _identidad.Usuario!.Id;
        DateTimeOffset ahora = _reloj.GetUtcNow();
        bool passwordIncorrecta = false;
        Usuario? destinatario = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
            Usuario? actor = await _unidad.Usuarios.ObtenerPorIdAsync(idActor, cancellationToken).ConfigureAwait(false);
            if (actor is not
                {
                    Activo: true, Rol: RolUsuario.Admin, EsPresidente: true,
                    SoloLectura: false, DebeCambiarPassword: false
                })
            {
                throw new ReglaAdministracionUsuariosException("Solo el presidente activo autenticado puede transferir la presidencia.");
            }

            if (actor.BloqueadoHasta is { } bloqueo && bloqueo > ahora)
            {
                throw new ReglaAdministracionUsuariosException("La cuenta está bloqueada temporalmente.");
            }

            if (!_passwords.Verificar(solicitud.PasswordActual, actor.PasswordHash).EsValida)
            {
                RegistrarIntentoFallido(actor, ahora);
                _unidad.Usuarios.Actualizar(actor);
                await _unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    IdUsuario = actor.Id,
                    Accion = "TRANSFERENCIA_PRESIDENCIA_FALLIDA",
                    Entidad = "ADMINISTRACION",
                    IdEntidad = actor.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DatosDespues = System.Text.Json.JsonSerializer.Serialize(new { resultado = "rechazada", motivo = "reautenticacion_fallida" }),
                    FechaHora = ahora,
                    DireccionIp = _contextoAuditoria?.DireccionIp,
                    Equipo = _contextoAuditoria?.Equipo
                }, cancellationToken).ConfigureAwait(false);
                await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
                await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
                passwordIncorrecta = true;
            }
            else
            {
                if (solicitud.IdDestinatario == actor.Id)
                {
                    throw new ReglaAdministracionUsuariosException("Seleccione otro administrador como destinatario.");
                }

                destinatario = await _unidad.Usuarios.ObtenerPorIdAsync(solicitud.IdDestinatario, cancellationToken)
                    .ConfigureAwait(false);
                if (destinatario is not
                    {
                        Activo: true, Rol: RolUsuario.Admin, EsPresidente: false,
                        SoloLectura: false, DebeCambiarPassword: false
                    }
                    || destinatario.BloqueadoHasta is { } bloqueoDestinatario && bloqueoDestinatario > ahora)
                {
                    throw new ReglaAdministracionUsuariosException("El destinatario debe ser otro administrador activo que cumpla las restricciones de seguridad.");
                }

                Usuario? presidente = await _unidad.Usuarios.ObtenerPresidenteAsync(cancellationToken).ConfigureAwait(false);
                if (presidente?.Id != actor.Id)
                {
                    throw new ReglaAdministracionUsuariosException("La presidencia cambió. Actualice la lista y vuelva a iniciar sesión.");
                }

                actor.EsPresidente = false;
                destinatario.EsPresidente = true;
                actor.IntentosFallidos = 0;
                actor.BloqueadoHasta = null;
                _unidad.Usuarios.Actualizar(actor);
                _unidad.Usuarios.Actualizar(destinatario);
                int sesionesRevocadas = await _unidad.Sesiones.RevocarActivasAsync(actor.Id, ahora, cancellationToken)
                    .ConfigureAwait(false);
                await _unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    IdUsuario = actor.Id,
                    Accion = "PRESIDENCIA_TRANSFERIDA",
                    Entidad = "ADMINISTRACION",
                    IdEntidad = destinatario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DatosAntes = System.Text.Json.JsonSerializer.Serialize(new { idPresidente = actor.Id, esPresidente = true }),
                    DatosDespues = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        idPresidenteAnterior = actor.Id,
                        idNuevoPresidente = destinatario.Id,
                        esPresidente = true,
                        sesionesAnterioresRevocadas = sesionesRevocadas
                    }),
                    FechaHora = ahora,
                    DireccionIp = _contextoAuditoria?.DireccionIp,
                    Equipo = _contextoAuditoria?.Equipo
                }, cancellationToken).ConfigureAwait(false);
                await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
                await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        if (passwordIncorrecta)
        {
            throw new ConfirmacionPresidencialFallidaException();
        }

        return Mapear(destinatario!);
    }

    private void RegistrarIntentoFallido(Usuario cuenta, DateTimeOffset ahora)
    {
        cuenta.IntentosFallidos++;
        if (cuenta.IntentosFallidos >= Math.Max(1, _opcionesAutenticacion.MaxIntentosFallidos))
        {
            cuenta.BloqueadoHasta = ahora.AddMinutes(Math.Max(1, _opcionesAutenticacion.MinutosBloqueo));
            cuenta.IntentosFallidos = 0;
        }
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

    private async Task<Usuario> ObtenerActorVigenteAsync(CancellationToken cancellationToken)
    {
        int idActor = _identidad.Usuario?.Id
            ?? throw new ReglaAdministracionUsuariosException("Se requiere una sesión administrativa activa.");
        Usuario? actor = await _unidad.Usuarios.ObtenerVigenteAsync(idActor, cancellationToken).ConfigureAwait(false);
        if (actor is not { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false, DebeCambiarPassword: false })
        {
            throw new Rerum.Application.Operaciones.AccesoOperacionDenegadoException("Los permisos de la cuenta cambiaron.");
        }
        return actor;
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
