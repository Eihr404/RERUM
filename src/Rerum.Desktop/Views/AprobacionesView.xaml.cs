using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Movimientos;
using Rerum.Contracts.Prestamos;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Movimientos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public sealed partial class AprobacionesView : UserControl
{
    private CancellationTokenSource? _vigencia;
    private FilaSolicitud[] _solicitudes = [];

    public AprobacionesView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e)
    {
        _vigencia ??= new();
        await EjecutarAsync(ListarAsync);
    }

    private void AlDescargar(object sender, RoutedEventArgs e)
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        _solicitudes = [];
        Tabla.ItemsSource = null;
    }

    private async void Actualizar(object sender, RoutedEventArgs e) => await EjecutarAsync(ListarAsync);

    private async Task ListarAsync(ContextoModulo contexto, CancellationToken ct)
    {
        var bandeja = await BajasView.EnviarAsync<BandejaAprobacionesDto>(contexto, HttpMethod.Get,
            "/aprobaciones/pendientes", null, ct) ?? new();
        _solicitudes = bandeja.Compras.Concat(bandeja.Movimientos).Concat(bandeja.Prestamos).Concat(bandeja.Bajas)
            .Select(solicitud => new FilaSolicitud(solicitud)).OrderByDescending(fila => fila.Registro.FechaHoraSolicitud).ToArray();
        Filtrar();
    }

    private void CambiarFiltro(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && IsEnabled)
        {
            Filtrar();
        }
    }

    private void Filtrar()
    {
        if (Desde.SelectedDate > Hasta.SelectedDate)
        {
            Tabla.ItemsSource = null;
            Estado.Text = "La fecha inicial debe ser anterior o igual a la fecha final.";
            return;
        }

        string? tipo = (Tipo.SelectedItem as ComboBoxItem)?.Content as string;
        string texto = Texto.Text.Trim();
        string solicitante = Solicitante.Text.Trim();
        var filas = _solicitudes.Where(fila => (Tipo.SelectedIndex <= 0 || fila.Tipo == tipo)
            && (Desde.SelectedDate is not { } desde || fila.FechaDia >= desde)
            && (Hasta.SelectedDate is not { } hasta || fila.FechaDia <= hasta)
            && fila.Registro.Solicitante.Contains(solicitante, StringComparison.CurrentCultureIgnoreCase)
            && (fila.Resumen.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || fila.Registro.Id.ToString(CultureInfo.InvariantCulture).Contains(texto, StringComparison.Ordinal))).ToArray();
        Tabla.ItemsSource = filas;
        Estado.Text = filas.Length == 0 ? "No hay solicitudes pendientes para estos filtros." : $"{filas.Length} solicitudes pendientes.";
    }

    private async void Detalle(object sender, RoutedEventArgs e)
    {
        if (Tabla.SelectedItem is not FilaSolicitud fila || Window.GetWindow(this) is not { } owner)
        {
            return;
        }

        await EjecutarAsync(async (contexto, ct) =>
        {
            int id = fila.Registro.Id;
            switch (fila.Registro.Tipo)
            {
                case "COMPRA":
                    var cliente = new ClienteAdquisiciones(contexto);
                    var compra = await cliente.DetalleCompraAsync(id, ct);
                    ct.ThrowIfCancellationRequested();
                    ComprasView.MostrarDetalle(owner, compra, true, contexto, cliente, ct);
                    break;
                case "MOVIMIENTO":
                    string ruta = string.Create(CultureInfo.InvariantCulture, $"/api/movimientos/{id}");
                    var detalle = await BajasView.EnviarAsync<MovimientoDto>(contexto, HttpMethod.Get, ruta, null, ct);
                    var documentos = await BajasView.EnviarAsync<DocumentoDto[]>(contexto, HttpMethod.Get, ruta + "/documentos", null, ct);
                    if (detalle is not null)
                    {
                        MovimientosView.MostrarDetalle(owner, contexto, detalle, documentos ?? [], true, ct);
                    }

                    break;
                case "PRESTAMO":
                    await MostrarPrestamoAsync(owner, contexto, id, ct);
                    break;
                case "BAJA":
                    await BajasView.MostrarDetalleAsync(owner, contexto, id, ct);
                    break;
            }

            await ListarAsync(contexto, ct);
        });
    }

    private static async Task MostrarPrestamoAsync(Window owner, ContextoModulo contexto, int id, CancellationToken ct)
    {
        string ruta = string.Create(CultureInfo.InvariantCulture, $"/prestamos/{id}");
        if (await BajasView.EnviarAsync<PrestamoDto>(contexto, HttpMethod.Get, ruta, null, ct) is not { } prestamo)
        {
            return;
        }

        var ventana = new VentanaAdquisiciones(owner, "Detalle de préstamo");
        ventana.Cuerpo.Children.Add(new TextBlock
        {
            Text = $"{prestamo.Trabajador}\nHasta {BajasView.FechaLocal(prestamo.FechaHoraLimite)}\n"
                + string.Join("\n", prestamo.Detalles.Select(activo => $"{activo.Producto} · {activo.CodigoBarras}")),
            TextWrapping = TextWrapping.Wrap
        });
        if (prestamo.EstadoAprobacion == "PENDIENTE")
        {
            BajasView.MostrarDecision(ventana, contexto, ruta, ct);
        }
        else
        {
            ventana.AgregarAcciones("Cerrar");
            ventana.ShowDialog();
        }
    }

    private async Task EjecutarAsync(Func<ContextoModulo, CancellationToken, Task> operacion)
    {
        if (!IsEnabled || _vigencia is not { } vigencia || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        IsEnabled = false;
        Estado.Text = "Consultando…";
        try
        {
            await operacion(contexto, vigencia.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error) when (error is ApiClienteException or HttpRequestException)
        {
            Estado.Text = error.Message;
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private sealed record FilaSolicitud(SolicitudPendienteDto Registro)
    {
        public string Tipo => Registro.Tipo switch
        {
            "COMPRA" => "Compra",
            "MOVIMIENTO" when Registro.Resumen.StartsWith("REPOSICION", StringComparison.Ordinal) => "Reposición",
            "MOVIMIENTO" => "Movimiento",
            "PRESTAMO" => "Préstamo",
            "BAJA" => "Baja",
            _ => Registro.Tipo
        };
        public DateTime FechaDia => TimeZoneInfo.ConvertTime(Registro.FechaHoraSolicitud, ZonaHorariaCliente.Local).Date;
        public string Fecha => BajasView.FechaLocal(Registro.FechaHoraSolicitud);
        public string Resumen
        {
            get
            {
                int separador = Registro.Resumen.IndexOf(';');
                if (separador < 0)
                {
                    return Registro.Resumen;
                }

                string detalle = Registro.Resumen[(separador + 1)..].TrimStart();
                return Registro.Tipo switch
                {
                    "MOVIMIENTO" => detalle,
                    "BAJA" => $"{BajasView.Etiqueta(Registro.Resumen[..separador])} · {detalle}",
                    _ => Registro.Resumen
                };
            }
        }
    }
}
