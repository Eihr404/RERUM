using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Rerum.Contracts.Indicadores;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public partial class ReportesView : UserControl, IDisposable
{
    private static readonly string[] Tipos = ["resumen", "inventario", "categorias", "consumo-producto", "consumo-trabajador",
        "consumo-area", "compras-proveedor", "compras-periodo", "prestamos", "devoluciones", "bajas"];
    private CancellationTokenSource? _vigencia;
    private ValorIndicadorDto[] _filas = [];
    private bool _cargando;

    public ReportesView()
    {
        InitializeComponent();
        TimeZoneInfo zona = TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
        DateOnly hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zona).DateTime);
        Desde.SelectedDate = hoy.AddDays(-29).ToDateTime(TimeOnly.MinValue);
        Hasta.SelectedDate = hoy.ToDateTime(TimeOnly.MinValue);
        Loaded += async (_, _) => await ConsultarAsync();
        IsVisibleChanged += async (_, args) =>
        {
            if ((bool)args.NewValue)
            {
                await ConsultarAsync();
            }
            else
            {
                CancelarConsulta();
            }
        };
    }

    private async void Consultar(object sender, RoutedEventArgs e) => await ConsultarAsync();

    private void SeleccionarTipo(object sender, SelectionChangedEventArgs e)
    {
        if (Nota is null || Tipo.SelectedIndex < 0)
        {
            return;
        }

        Nota.Text = Tipo.SelectedIndex is 1 or 2
            ? "El inventario refleja el estado actual; no representa una fotografía histórica."
                : Tipo.SelectedIndex == 5
                ? "El área corresponde a la asignación actual del trabajador, no a un historial por fecha. Las cantidades se separan por producto para conservar sus unidades."
                : "Las operaciones se filtran por fechas locales de Ecuador y solo cuentan operaciones efectivas aprobadas.";
    }

    private async Task ConsultarAsync()
    {
        if (_cargando || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        if (Desde.SelectedDate is not { } d || Hasta.SelectedDate is not { } h)
        {
            Estado.Text = "Seleccione las dos fechas del período.";
            return;
        }

        DateOnly desde = DateOnly.FromDateTime(d), hasta = DateOnly.FromDateTime(h);
        if (desde > hasta)
        {
            Estado.Text = "La fecha inicial no puede ser posterior a la final.";
            return;
        }

        _cargando = true;
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = new();
        Estado.Text = "Consultando indicadores…";
        try
        {
            if (Tipo.SelectedIndex == 0)
            {
                IndicadoresResumenDto resumen = await new ClienteIndicadoresApi(contexto).ResumenAsync(desde, hasta, _vigencia.Token);
                _filas = Resumen(resumen);
            }
            else
            {
                ReportesIndicadoresDto datos = await new ClienteIndicadoresApi(contexto).ReportesAsync(desde, hasta, _vigencia.Token);
                _filas = Seleccionar(datos, Tipo.SelectedIndex - 1).ToArray();
            }
            Tabla.ItemsSource = _filas;
            Vacio.Visibility = _filas.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Estado.Text = $"{_filas.Length} fila(s) · {desde:dd/MM/yyyy} a {hasta:dd/MM/yyyy}.";
        }
        catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
        {
            if (ex is not OperationCanceledException)
            {
                Estado.Text = "No se pudo consultar: " + ex.Message;
            }
        }
        finally
        {
            _cargando = false;
        }
    }

    private async void Exportar(object sender, RoutedEventArgs e)
    {
        if (Tipo.SelectedIndex < 0 || Desde.SelectedDate is not { } d || Hasta.SelectedDate is not { } h
            || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        DateOnly desde = DateOnly.FromDateTime(d), hasta = DateOnly.FromDateTime(h);
        if (desde > hasta)
        {
            Estado.Text = "La fecha inicial no puede ser posterior a la final.";
            return;
        }

        var dialogo = new SaveFileDialog
        {
            Filter = "Libro Excel (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            AddExtension = true,
            FileName = $"rerum-{Tipos[Tipo.SelectedIndex]}-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.xlsx",
            OverwritePrompt = true
        };
        if (dialogo.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        _vigencia ??= new();
        try
        {
            Estado.Text = "Generando archivo Excel…";
            byte[] archivo = await new ClienteIndicadoresApi(contexto).ReporteExcelAsync(Tipos[Tipo.SelectedIndex], desde, hasta, _vigencia.Token);
            await File.WriteAllBytesAsync(dialogo.FileName, archivo, _vigencia.Token);
            Estado.Text = "Archivo Excel guardado con valores numéricos y filtros seleccionados.";
        }
        catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or IOException or OperationCanceledException)
        {
            if (ex is not OperationCanceledException)
            {
                Estado.Text = "No se pudo exportar: " + ex.Message;
            }
        }
    }

    private static IReadOnlyList<ValorIndicadorDto> Seleccionar(ReportesIndicadoresDto datos, int indice) => indice switch
    {
        0 => datos.Inventario,
        1 => datos.InventarioPorCategoria,
        2 => datos.ConsumoPorProducto,
        3 => datos.ConsumoPorTrabajador,
        4 => datos.ConsumoPorAreaActual,
        5 => datos.ComprasPorProveedor,
        6 => datos.ComprasPorPeriodo,
        7 => datos.PrestamosPorPeriodo,
        8 => datos.DevolucionesPorPeriodo,
        9 => datos.BajasPorTipo,
        _ => []
    };

    private static ValorIndicadorDto[] Resumen(IndicadoresResumenDto datos) =>
    [
        new("Productos habilitados (no dados de baja)", datos.ProductosActivos),
        new("Productos bajo mínimo", datos.ProductosBajoMinimo),
        new("Usuarios activos", datos.UsuariosActivos),
        new("Trabajadores activos", datos.TrabajadoresActivos),
        new("Préstamos registrados en período", datos.PrestamosEnPeriodo),
        new("Préstamos aprobados en período", datos.PrestamosAprobadosEnPeriodo),
        new("Devoluciones en período", datos.DevolucionesEnPeriodo),
        new("Préstamos pendientes", datos.PrestamosPendientes),
        new("Préstamos vencidos", datos.PrestamosAtrasados),
        new("Bajas en período", datos.BajasEnPeriodo),
        new("Bajas físicas", datos.BajasFisicas),
        new("Bajas lógicas", datos.BajasLogicas),
        new("Bajas pendientes", datos.BajasPendientes)
    ];

    public void Dispose()
    {
        CancelarConsulta();
        GC.SuppressFinalize(this);
    }

    private void CancelarConsulta()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
    }
}
