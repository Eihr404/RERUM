using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Application.Trabajadores;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;

namespace Rerum.Application.Movimientos;

public sealed record LineaMovimiento(string Codigo, decimal Cantidad, IReadOnlyList<CantidadPorTalla> Tallas);

public sealed record FiltroMovimiento(int Actor, string? Buscar, TipoMovimiento? Tipo, EstadoAprobacion? Estado,
    string? Producto, int? Trabajador, DateTimeOffset? Desde, DateTimeOffset? Hasta, int Pagina, int Tamano);

public sealed class MovimientosService(IUnidadDeTrabajo unidad, IContextoUsuario identidad, TimeProvider reloj,
    RutasServidor rutas, IComprobadorArchivos archivos, IAlmacenDocumental? almacen = null)
{
    private static readonly HashSet<string> Extensiones = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".doc", ".docx", ".xls", ".xlsx"
    };

    public Task<(IReadOnlyList<Movimiento> Elementos, int Total)> BuscarAsync(FiltroMovimiento filtro, CancellationToken ct)
    {
        Usuario actor = Actor();
        return unidad.Movimientos.BuscarAsync(filtro with { Actor = actor.Rol == RolUsuario.Admin ? 0 : actor.Id }, ct);
    }

    public async Task<Movimiento> DetalleAsync(int id, CancellationToken ct)
    {
        Usuario actor = Actor();
        var movimiento = await unidad.Movimientos.ObtenerConDetallesAsync(id, ct).ConfigureAwait(false);
        return movimiento is not null && (actor.Rol == RolUsuario.Admin || movimiento.IdAdmin == actor.Id)
            ? movimiento : throw new RecursoNoEncontradoException("Movimiento no encontrado.");
    }

    public async Task<IReadOnlyList<Documento>> DocumentosAsync(int id, CancellationToken ct)
    {
        await DetalleAsync(id, ct).ConfigureAwait(false);
        return await unidad.Documentos.ListarPorMovimientoAsync(id, ct).ConfigureAwait(false);
    }

    public async Task<Documento> ActualizarDocumentoAsync(int id, int idDocumento, string? nuevaRuta, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            Usuario actor = await ValidarEscrituraAsync(unidad, identidad, ct).ConfigureAwait(false);
            if (actor.Rol != RolUsuario.Admin)
            {
                throw new AccesoOperacionDenegadoException("Se requiere un administrador.");
            }

            await unidad.BloquearOperacionAsync("MOVIMIENTO", id, ct).ConfigureAwait(false);
            if (await unidad.Documentos.ObtenerPorIdAsync(idDocumento, ct).ConfigureAwait(false) is not { } documento
                || documento.IdMovimiento != id)
            {
                throw new RecursoNoEncontradoException("Documento no encontrado.");
            }

            if (nuevaRuta is not null)
            {
                if (RutasDocumentales.EsAdministrada(documento.Ruta.Valor))
                {
                    throw new ConflictoOperacionException("La ubicación de un archivo administrado no se puede cambiar por una referencia.");
                }

                var ruta = ValidarRuta(nuevaRuta);
                documento.ReasignarRuta(ruta, Path.GetFileName(ruta.Valor), reloj.GetUtcNow());
            }
            else
            {
                if (string.IsNullOrWhiteSpace(rutas.Documentos))
                {
                    throw new ConflictoOperacionException("La carpeta documental no está configurada.");
                }

                documento.MarcarVerificacion(archivos.Existe(documento.Ruta.Resolver(rutas.Documentos)), reloj.GetUtcNow());
            }

            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return documento;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<Movimiento> RegistrarAsync(int trabajador, TipoMovimiento tipo, IReadOnlyList<LineaMovimiento> lineas,
        string? ruta, CancellationToken ct, ArchivoDocumental? archivo = null, bool? autorizarAhora = null)
    {
        if (!Enum.IsDefined(tipo) || lineas.Count is < 1 or > 50)
        {
            throw new ArgumentException("Seleccione el tipo y entre uno y 50 productos.");
        }

        if (tipo == TipoMovimiento.Reposicion)
        {
            throw new ConflictoOperacionException(
                "Las reposiciones nuevas deben registrarse desde Compras.", "reposicion_movimientos_retirada");
        }

        if (archivo is not null && !string.IsNullOrWhiteSpace(ruta))
        {
            throw new CampoCatalogoInvalidoException("Documento", "Seleccione un solo modo de adjuntar la evidencia.");
        }

        RutaDocumento? referencia = string.IsNullOrWhiteSpace(ruta) ? null : ValidarRuta(ruta);
        ArchivoPreparado? adjunto = null;
        bool confirmacionIniciada = false;
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            Usuario actor = await ValidarEscrituraAsync(unidad, identidad, ct).ConfigureAwait(false);
            await BloquearInventarioAsync(unidad, ct).ConfigureAwait(false);
            await ValidarTrabajadorAsync(unidad, trabajador, ct).ConfigureAwait(false);
            DateTimeOffset ahora = reloj.GetUtcNow();
            bool directo = actor.Rol == RolUsuario.Admin || autorizarAhora == true;
            var movimiento = new Movimiento
            {
                IdAdmin = actor.Id,
                IdTrabajador = trabajador,
                Tipo = tipo,
                FechaHora = ahora,
                FechaHoraSolicitud = ahora
            };
            var plan = await PrepararAsync(unidad, tipo, lineas, directo, ct).ConfigureAwait(false);
            movimiento.Cantidad = plan.Sum(item => item.Linea.Cantidad);
            ComprasService.ValidarDecimal(movimiento.Cantidad, "Cantidad", positivo: true);
            foreach (var item in plan)
            {
                movimiento.Detalles.Add(new() { CodigoBarras = item.Producto.CodigoBarras, Cantidad = item.Linea.Cantidad });
            }

            movimiento.Validar();
            if (directo)
            {
                movimiento.Aprobar(actor.Id, ahora);
            }

            if (archivo is not null)
            {
                adjunto = await (almacen ?? throw new InvalidOperationException("Almacenamiento documental no registrado."))
                    .PrepararAsync(archivo, ct).ConfigureAwait(false);
                referencia = RutaDocumento.Crear(adjunto.Ruta);
            }

            await unidad.Movimientos.AgregarAsync(movimiento, ct).ConfigureAwait(false);
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            if (directo)
            {
                await AplicarAsync(unidad, movimiento, plan, actor.Id, ahora, ct).ConfigureAwait(false);
                if (actor.Rol == RolUsuario.Asistente)
                {
                    await unidad.Auditoria.AgregarAsync(new Auditoria
                    {
                        Accion = "MOVIMIENTO_AUTOAUTORIZADO",
                        Entidad = "movimiento",
                        IdEntidad = movimiento.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        IdUsuario = actor.Id,
                        FechaHora = ahora
                    }, ct).ConfigureAwait(false);
                }
            }

            if (referencia is not null)
            {
                var documento = new Documento
                {
                    IdMovimiento = movimiento.Id,
                    IdAdmin = actor.Id,
                    NombreArchivo = adjunto?.Nombre ?? Path.GetFileName(referencia.Valor),
                    Ruta = referencia,
                    FechaRegistro = ahora,
                    FechaVerificacion = ahora
                };
                documento.Validar();
                await unidad.Documentos.AgregarAsync(documento, ct).ConfigureAwait(false);
            }

            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            confirmacionIniciada = true;
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return movimiento;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            if (!confirmacionIniciada && adjunto is not null)
            {
                almacen!.Descartar(adjunto);
            }

            throw;
        }
    }

    internal static async Task<Usuario> ValidarEscrituraAsync(IUnidadDeTrabajo unidad, IContextoUsuario identidad, CancellationToken ct)
    {
        if (identidad.Usuario is not { Activo: true, SoloLectura: false, DebeCambiarPassword: false } sesion
            || await unidad.Usuarios.ObtenerVigenteAsync(sesion.Id, ct).ConfigureAwait(false)
                is not { Activo: true, SoloLectura: false, DebeCambiarPassword: false, Rol: RolUsuario.Admin or RolUsuario.Asistente } actor
            || sesion.Rol != actor.Rol)
        {
            throw new AccesoOperacionDenegadoException("Se requiere una sesión con permiso de escritura.");
        }

        return actor;
    }

    internal static async Task AprobarPendienteAsync(IUnidadDeTrabajo unidad, Movimiento movimiento, int actor,
        DateTimeOffset ahora, CancellationToken ct, IReadOnlyDictionary<string, IReadOnlyList<CantidadPorTalla>>? distribuciones = null)
    {
        if (movimiento.EstadoAprobacion != EstadoAprobacion.Pendiente)
        {
            throw new ReglaNegocioException("Solo un movimiento pendiente puede aprobarse.");
        }

        await BloquearInventarioAsync(unidad, ct).ConfigureAwait(false);
        await ValidarTrabajadorAsync(unidad, movimiento.IdTrabajador, ct).ConfigureAwait(false);
        movimiento.Validar();
        if (movimiento.Tipo == TipoMovimiento.Salida && distribuciones is { Count: > 0 })
        {
            throw new CampoCatalogoInvalidoException("Tallas", "La salida pendiente no conserva la talla solicitada.");
        }

        if (distribuciones is not null && distribuciones.Keys.Any(codigo =>
            !movimiento.Detalles.Any(item => string.Equals(item.CodigoBarras, codigo, StringComparison.Ordinal))))
        {
            throw new CampoCatalogoInvalidoException("Tallas", "La distribución contiene un producto que no pertenece a la solicitud.");
        }

        var lineas = movimiento.Detalles.Select(item => new LineaMovimiento(item.CodigoBarras, item.Cantidad,
            distribuciones?.GetValueOrDefault(item.CodigoBarras) ?? [])).ToArray();
        var plan = await PrepararAsync(unidad, movimiento.Tipo, lineas, true, ct).ConfigureAwait(false);
        await AplicarAsync(unidad, movimiento, plan, actor, ahora, ct).ConfigureAwait(false);
        movimiento.Aprobar(actor, ahora);
    }

    private static async Task BloquearInventarioAsync(IUnidadDeTrabajo unidad, CancellationToken ct)
    {
        await EfectosInventario.BloquearActivosAsync(unidad, ct).ConfigureAwait(false);
        await unidad.BloquearOperacionAsync(TrabajadoresService.ClaveGestion, 1, ct).ConfigureAwait(false);
        await unidad.BloquearOperacionAsync(CatalogosInventarioService.ClaveBloqueo, 1, ct).ConfigureAwait(false);
    }

    private static async Task ValidarTrabajadorAsync(IUnidadDeTrabajo unidad, int id, CancellationToken ct)
    {
        if (id <= 0 || await unidad.Trabajadores.ObtenerPorIdAsync(id, ct).ConfigureAwait(false) is not { Activo: true })
        {
            throw new CampoCatalogoInvalidoException("IdTrabajador", "Seleccione un trabajador activo.");
        }
    }

    private static async Task<List<Cambio>> PrepararAsync(IUnidadDeTrabajo unidad, TipoMovimiento tipo,
        IReadOnlyList<LineaMovimiento> lineas, bool directo, CancellationToken ct)
    {
        bool salida = tipo == TipoMovimiento.Salida;
        var plan = new List<Cambio>();
        var usados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in lineas.OrderBy(item => item.Codigo, StringComparer.Ordinal))
        {
            string codigo = CatalogosInventarioService.ValidarCampo(linea.Codigo, 50, "CodigoBarras");
            if (!usados.Add(codigo))
            {
                throw new CampoCatalogoInvalidoException("Detalles", "Cada producto debe figurar una sola vez.");
            }

            ComprasService.ValidarDecimal(linea.Cantidad, "Cantidad", positivo: true);
            if (await unidad.Productos.ObtenerPorIdAsync(codigo, ct).ConfigureAwait(false)
                    is not { Tipo: TipoProducto.Consumible, Estado: EstadoProducto.Disponible } producto
                || await unidad.Productos.ObtenerDetalleAsync(codigo, ct).ConfigureAwait(false) is not { } control)
            {
                throw new CampoCatalogoInvalidoException("CodigoBarras", "Seleccione un consumible disponible por su código interno.");
            }

            ControlExistencias.ValidarReposicion(control, linea.Cantidad);
            decimal saldo = producto.CantidadActual + (salida ? -linea.Cantidad : linea.Cantidad);
            if (saldo < 0)
            {
                throw new CampoCatalogoInvalidoException("Cantidad", "El producto no tiene stock suficiente.");
            }

            ComprasService.ValidarDecimal(saldo, "Existencias");
            var cambios = new List<CambioTalla>();
            if (control.Tallas.Count > 0)
            {
                if (!directo)
                {
                    if (salida || linea.Tallas.Count > 0)
                    {
                        throw new CampoCatalogoInvalidoException("Tallas",
                            "La salida no se registró. El sistema aún no puede conservar las tallas elegidas en una solicitud pendiente. Use la autorización directa si su cuenta la permite.");
                    }

                    plan.Add(new(linea, producto, cambios));
                    continue;
                }

                var vigentes = control.Tallas.ToDictionary(item => item.IdTalla, item => item.CantidadTalla);
                var ids = new HashSet<int>();
                foreach (var talla in linea.Tallas)
                {
                    int anterior = vigentes.GetValueOrDefault(talla.IdTalla);
                    if (!ids.Add(talla.IdTalla) || talla.Cantidad <= 0
                        || (salida ? talla.Cantidad > anterior :
                            await unidad.Tallas.ObtenerPorIdAsync(talla.IdTalla, ct).ConfigureAwait(false) is null))
                    {
                        throw new CampoCatalogoInvalidoException("Tallas", "Seleccione tallas válidas y cantidades disponibles.");
                    }

                    cambios.Add(new(talla.IdTalla, anterior, checked(anterior + (salida ? -talla.Cantidad : talla.Cantidad))));
                }

                if (cambios.Sum(talla => Math.Abs((long)talla.Anterior - talla.Posterior)) != linea.Cantidad)
                {
                    throw new CampoCatalogoInvalidoException("Tallas", "La suma de tallas debe coincidir con el total.");
                }

                if (saldo == 0)
                {
                    throw new CampoCatalogoInvalidoException("Tallas", "Agotar todas las tallas eliminaría la modalidad de control. La operación requiere conciliación.");
                }
            }
            else if (linea.Tallas.Count != 0)
            {
                throw new CampoCatalogoInvalidoException("Tallas", "El producto se controla por unidad de medida.");
            }

            plan.Add(new(linea, producto, cambios));
        }

        return plan;
    }

    private static async Task AplicarAsync(IUnidadDeTrabajo unidad, Movimiento movimiento, List<Cambio> plan,
        int actor, DateTimeOffset ahora, CancellationToken ct)
    {
        bool salida = movimiento.Tipo == TipoMovimiento.Salida;
        foreach (var item in plan)
        {
            decimal anterior = item.Producto.CantidadActual;
            if (salida)
            {
                item.Producto.RegistrarSalida(item.Linea.Cantidad);
            }
            else
            {
                item.Producto.RegistrarEntrada(item.Linea.Cantidad);
            }

            if (item.Tallas.Count == 0)
            {
                await AuditarAsync(null, item.Linea.Cantidad).ConfigureAwait(false);
            }

            foreach (var talla in item.Tallas)
            {
                await unidad.Productos.AplicarSaldoTallaAsync(item.Producto.CodigoBarras, talla.Id, talla.Posterior, ct).ConfigureAwait(false);
                await AuditarAsync(talla, Math.Abs(talla.Anterior - talla.Posterior)).ConfigureAwait(false);
            }

            async Task AuditarAsync(CambioTalla? talla, decimal cantidad)
            {
                var antes = new
                {
                    idMovimiento = movimiento.Id,
                    idTrabajador = movimiento.IdTrabajador,
                    cantidadActual = anterior,
                    idTalla = talla?.Id,
                    cantidadTalla = talla?.Anterior
                };
                var despues = new
                {
                    idMovimiento = movimiento.Id,
                    idTrabajador = movimiento.IdTrabajador,
                    cantidadActual = item.Producto.CantidadActual,
                    cantidad,
                    idTalla = talla?.Id,
                    cantidadTalla = talla?.Posterior
                };
                await unidad.Auditoria.AgregarAsync(new Auditoria
                {
                    Accion = salida ? "MOVIMIENTO_SALIDA" : "MOVIMIENTO_REPOSICION",
                    Entidad = "producto",
                    IdEntidad = item.Producto.CodigoBarras,
                    IdUsuario = actor,
                    FechaHora = ahora,
                    DatosAntes = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(antes)),
                    DatosDespues = ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(despues))
                }, ct).ConfigureAwait(false);
            }
        }
    }

    private Usuario Actor() => identidad.Usuario is { Activo: true, DebeCambiarPassword: false } actor
        ? actor : throw new AccesoOperacionDenegadoException("Se requiere una sesión vigente.");

    private RutaDocumento ValidarRuta(string texto)
    {
        if (texto.Length > 1000 || string.IsNullOrWhiteSpace(rutas.Documentos)
            || texto.Split('/', '\\').Any(segmento => segmento.EndsWith('.') || segmento.EndsWith(' ') || segmento.Contains(':')))
        {
            throw new CampoCatalogoInvalidoException("RutaDocumento", "Indique una ruta relativa válida dentro de la carpeta compartida.");
        }

        var ruta = RutaDocumento.Crear(texto);
        if (RutasDocumentales.EsAdministrada(ruta.Valor) || !Extensiones.Contains(Path.GetExtension(ruta.Valor))
            || !archivos.Existe(ruta.Resolver(rutas.Documentos)))
        {
            throw new CampoCatalogoInvalidoException("RutaDocumento", "No se encontró el documento en una ruta autorizada.");
        }

        return ruta;
    }

    private sealed record Cambio(LineaMovimiento Linea, Producto Producto, List<CambioTalla> Tallas);
    private sealed record CambioTalla(int Id, int Anterior, int Posterior);
}
