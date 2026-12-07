using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Windows.Input;
using Rerum.Contracts.Comun;
using Rerum.Desktop.Comun;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.ViewModels;

internal sealed class AuditoriaViewModel : BaseViewModel, IDisposable
{
    private readonly ClienteApi _cliente;
    private readonly IAlmacenSesion _sesion;
    private readonly IGestorSesionCliente _gestor;
    private CancellationTokenSource? _activacion;
    private IReadOnlyList<FilaAuditoria> _registros = [];
    private FilaAuditoria? _seleccion;
    private string? _detalle;
    private string _estado = "Consulta los registros del servidor.";
    private bool _ocupado;
    private int _pagina;
    private int _totalPaginas;
    private bool _cerrado;
    private string _filtros = string.Empty;

    public AuditoriaViewModel(ClienteApi cliente, IAlmacenSesion sesion, IGestorSesionCliente gestor)
    {
        _cliente = cliente;
        _sesion = sesion;
        _gestor = gestor;
        Buscar = new ComandoAsincrono(BuscarAsync, () => PuedeOperar);
        Limpiar = new ComandoAsincrono(LimpiarAsync, () => PuedeOperar);
        Anterior = new ComandoAsincrono(() => ListarAsync(_pagina - 1), () => PuedeOperar && _pagina > 1);
        Siguiente = new ComandoAsincrono(() => ListarAsync(_pagina + 1), () => PuedeOperar && _pagina < _totalPaginas);
        VerDetalle = new ComandoAsincrono(VerDetalleAsync, () => PuedeOperar && Seleccion is not null);
        _gestor.SesionFinalizada += AlFinalizarSesion;
    }

    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string UsuarioActor { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public ICommand Buscar { get; }
    public ICommand Limpiar { get; }
    public ICommand Anterior { get; }
    public ICommand Siguiente { get; }
    public ICommand VerDetalle { get; }
    public IReadOnlyList<FilaAuditoria> Registros { get => _registros; private set => EstablecerPropiedad(ref _registros, value); }
    public string Estado { get => _estado; private set => EstablecerPropiedad(ref _estado, value); }
    public string? Detalle { get => _detalle; private set => EstablecerPropiedad(ref _detalle, value); }
    public string Paginas => _totalPaginas == 0 ? string.Empty : $"Página {_pagina} de {_totalPaginas}";
    internal bool PuedeConsultar => !_cerrado && _sesion.EstaAutenticado
        && _sesion.UsuarioActual is { Activo: true, Rol: "r_admin" };
    private bool PuedeOperar => _activacion is not null && !_ocupado && PuedeConsultar;

    internal Task ActivarAsync()
    {
        if (_activacion is not null || !PuedeConsultar)
        {
            return Task.CompletedTask;
        }

        _activacion = new CancellationTokenSource();
        return BuscarAsync();
    }

    internal void Desactivar()
    {
        if (_activacion is not { } anterior)
        {
            return;
        }

        _activacion = null;
        anterior.Cancel();
        anterior.Dispose();
        _ocupado = false;
        Registros = [];
        Seleccion = null;
        Detalle = null;
        _pagina = _totalPaginas = 0;
        NotificarCambio(nameof(Paginas));
        ActualizarComandos();
    }

    public FilaAuditoria? Seleccion
    {
        get => _seleccion;
        set
        {
            if (EstablecerPropiedad(ref _seleccion, value))
            {
                Detalle = null;
                ActualizarComandos();
            }
        }
    }

    private Task BuscarAsync()
    {
        Seleccion = null;
        _pagina = 0;
        _totalPaginas = 0;
        Registros = [];
        NotificarCambio(nameof(Paginas));
        ActualizarComandos();
        if (!PresentacionAuditoria.IntentarIntervalo(Desde, Hasta, ZonaHorariaCliente.Local, out var inicio, out var fin))
        {
            Estado = "Revisa el intervalo. La fecha inicial debe ser igual o anterior a la final.";
            return Task.CompletedTask;
        }

        string filtros = string.Concat(new (string Campo, string Valor)[]
        {
            ("desde", inicio?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty),
            ("hasta", fin?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty),
            ("actor", Actor), ("usuarioActor", UsuarioActor), ("accion", Accion), ("entidad", Entidad)
        }.Where(filtro => !string.IsNullOrWhiteSpace(filtro.Valor))
          .Select(filtro => $"&{filtro.Campo}={Uri.EscapeDataString(filtro.Valor.Trim())}"));
        return ListarAsync(1, filtros);
    }

    private Task LimpiarAsync()
    {
        Desde = Hasta = null;
        Actor = UsuarioActor = Accion = Entidad = string.Empty;
        NotificarCambio(nameof(Desde));
        NotificarCambio(nameof(Hasta));
        NotificarCambio(nameof(Actor));
        NotificarCambio(nameof(UsuarioActor));
        NotificarCambio(nameof(Accion));
        NotificarCambio(nameof(Entidad));
        return BuscarAsync();
    }

    private Task ListarAsync(int pagina, string? filtros = null)
    {
        string consulta = filtros ?? _filtros;
        return ConsultarAsync<RespuestaPaginada<AuditoriaDto>>(
            $"/auditoria?pagina={pagina.ToString(CultureInfo.InvariantCulture)}{consulta}", respuesta =>
            {
                _filtros = consulta;
                Seleccion = null;
                Registros = respuesta.Elementos.Select(r => PresentacionAuditoria.Fila(r, ZonaHorariaCliente.Local)).ToArray();
                _pagina = respuesta.Pagina;
                _totalPaginas = respuesta.TotalPaginas;
                NotificarCambio(nameof(Paginas));
                Estado = Registros.Count == 0 ? "No hay registros para esos filtros." : $"{respuesta.Total} registros.";
            });
    }

    private Task VerDetalleAsync()
    {
        if (Seleccion is not { } registro)
        {
            return Task.CompletedTask;
        }

        return ConsultarAsync<DetalleAuditoriaDto>($"/auditoria/{registro.Registro.Id.ToString(CultureInfo.InvariantCulture)}", respuesta =>
        {
            if (Seleccion?.Registro.Id == registro.Registro.Id)
            {
                Detalle = $"Antes{Environment.NewLine}{PresentacionAuditoria.Detalle(respuesta.Antes)}{Environment.NewLine}{Environment.NewLine}"
                    + $"Después{Environment.NewLine}{PresentacionAuditoria.Detalle(respuesta.Despues)}";
            }

            Estado = "Detalle recibido.";
        });
    }

    private async Task ConsultarAsync<T>(string ruta, Action<T> mostrar)
    {
        if (!PuedeOperar || _activacion is not { } activacion
            || _sesion.Token is not { } token || _sesion.UrlServidor is not { } origen
            || !ConfiguracionServidor.IntentarDesdeHttps(origen.AbsoluteUri, out var destino))
        {
            return;
        }

        _ocupado = true;
        ActualizarComandos();
        Estado = "Consultando auditoría…";
        try
        {
            var resultado = await _cliente.EnviarAsync<T>(destino, HttpMethod.Get, ruta,
                autorizacion: new("Bearer", token), cancellationToken: activacion.Token);
            if (_activacion != activacion || !PuedeConsultar || _sesion.Token != token)
            {
                return;
            }

            if (resultado.CodigoHttp == HttpStatusCode.Unauthorized)
            {
                _gestor.ManejarNoAutenticado();
            }
            else if (resultado is { Estado: EstadoRespuestaApi.Correcta, Datos: { } datos })
            {
                mostrar(datos);
            }
            else
            {
                string campos = resultado.Error is { Errores.Count: > 0 } error
                    ? " " + string.Join(" ", error.Errores.SelectMany(campo => campo.Value)) : string.Empty;
                string referencia = resultado.Error?.Traza is { Length: > 0 } traza ? $" Referencia {traza}." : string.Empty;
                Estado = resultado.Mensaje + campos + referencia;
            }
        }
        catch (OperationCanceledException) when (_activacion != activacion)
        {
        }
        finally
        {
            if (_activacion == activacion)
            {
                _ocupado = false;
                ActualizarComandos();
            }
        }
    }

    private void ActualizarComandos()
    {
        foreach (var comando in new[] { Buscar, Limpiar, Anterior, Siguiente, VerDetalle })
        {
            ((ComandoAsincrono)comando).NotificarCambioEjecucion();
        }
    }

    private void AlFinalizarSesion(object? sender, SesionFinalizadaEventArgs e) => Dispose();

    public void Dispose()
    {
        if (_cerrado)
        {
            return;
        }

        _cerrado = true;
        _gestor.SesionFinalizada -= AlFinalizarSesion;
        Desactivar();
    }
}
