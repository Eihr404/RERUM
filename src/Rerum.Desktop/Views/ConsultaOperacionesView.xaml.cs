using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Bajas;
using Rerum.Contracts.Importaciones;
using Rerum.Contracts.Prestamos;
using Rerum.Contracts.Respaldos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

internal sealed record ConsultaModulo(ContextoModulo Contexto, string Ruta);

public sealed partial class ConsultaOperacionesView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;

    public ConsultaOperacionesView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e) => await ConsultarAsync();
    private async void Actualizar(object sender, RoutedEventArgs e) => await ConsultarAsync();
    private async void AlCambiarModulo(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            await ConsultarAsync();
        }
    }

    private void AlDescargar(object sender, RoutedEventArgs e) => Dispose();

    private async Task ConsultarAsync()
    {
        Dispose();
        if (DataContext is not ConsultaModulo consulta
            || consulta.Contexto.Sesion is not { UrlServidor: { } origen, Token: { } token })
        {
            return;
        }

        var vigencia = new CancellationTokenSource();
        _vigencia = vigencia;
        var ct = vigencia.Token;
        Estado.Text = "Consultando…";
        try
        {
            var filas = await (consulta.Ruta switch
            {
                "/prestamos" => CargarAsync<PrestamoDto>(p => Fila(p.Id, p.FechaHoraSalida, p.Trabajador, p.EstadoPrestamo)),
                "/bajas" => CargarAsync<BajaDto>(b => Fila(b.Id, b.FechaBaja, b.NombreProductoSnapshot, b.EstadoAprobacion)),
                "/importacion/historial" => CargarAsync<ImportacionDto>(i => Fila(i.Id, i.FechaHora, i.NombreArchivo, i.Estado)),
                "/respaldos" => CargarAsync<RespaldoDto>(r => Fila(r.Id, r.FechaHora, r.NombreArchivo,
                    r.Verificado ? "Catálogo comprobado" : "Sin comprobación")),
                _ => Task.FromResult(Array.Empty<FilaConsulta>())
            });
            if (_vigencia == vigencia)
            {
                Tabla.ItemsSource = filas;
                Estado.Text = filas.Length == 0 ? "No hay registros." : $"{filas.Length} registros.";
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException error)
        {
            if (_vigencia == vigencia)
            {
                Estado.Text = error.Message;
            }
        }

        async Task<FilaConsulta[]> CargarAsync<T>(Func<T, FilaConsulta> proyectar)
        {
            var datos = await consulta.Contexto.Cliente.EnviarAsync<T[]>(HttpMethod.Get, origen, consulta.Ruta, token, null, ct);
            return datos?.Select(proyectar).ToArray() ?? [];
        }
    }

    private static FilaConsulta Fila(int id, DateTimeOffset fecha, string descripcion, string estado)
        => new(id, TimeZoneInfo.ConvertTime(fecha, ZonaHorariaCliente.Local)
            .ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), descripcion, estado);

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        Tabla.ItemsSource = null;
        GC.SuppressFinalize(this);
    }

    private sealed record FilaConsulta(int Id, string Fecha, string Descripcion, string Estado);
}
