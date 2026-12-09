using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Rerum.Contracts.Importaciones;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public sealed partial class ImportacionView : UserControl
{
    private const int MaximoBytes = 10 * 1024 * 1024;
    private CancellationTokenSource? _vigencia;
    private byte[]? _contenido;
    private string? _nombre;
    private ImportacionDto? _previa;

    public ImportacionView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e)
    {
        _vigencia ??= new();
        await EjecutarAsync(CargarHistorialAsync);
    }

    private void AlDescargar(object sender, RoutedEventArgs e)
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        Limpiar();
    }

    private async void Seleccionar(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog { Filter = "Libro Excel (*.xlsx)|*.xlsx", CheckFileExists = true };
        if (dialogo.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        Limpiar();
        await EjecutarAsync(async ct =>
        {
            await using var flujo = File.OpenRead(dialogo.FileName);
            if (!string.Equals(Path.GetExtension(dialogo.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase)
                || flujo.Length is <= 0 or > MaximoBytes)
            {
                Estado.Text = "Seleccione un archivo .xlsx de hasta 10 MB que contenga datos.";
                return;
            }

            var bytes = new byte[flujo.Length];
            await flujo.ReadExactlyAsync(bytes, ct);
            ct.ThrowIfCancellationRequested();
            _contenido = bytes;
            _nombre = Path.GetFileName(dialogo.FileName);
            Archivo.Text = $"{_nombre} · {bytes.Length:N0} bytes";
            VistaPrevia.IsEnabled = true;
        });
    }

    private async void Previsualizar(object sender, RoutedEventArgs e)
        => await EjecutarAsync(ct => EnviarAsync(confirmar: false, ct));

    private async void DescargarPlantilla(object sender, RoutedEventArgs e)
    {
        var dialogo = new SaveFileDialog
        {
            Filter = "Libro Excel (*.xlsx)|*.xlsx",
            FileName = "Plantilla inventario RERUM.xlsx",
            DefaultExt = ".xlsx",
            AddExtension = true
        };
        if (dialogo.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        await EjecutarAsync(async ct =>
        {
            if (await SolicitarAsync<PlantillaImportacionDto>(HttpMethod.Get, "/importacion/plantilla", null, ct) is { } plantilla)
            {
                await File.WriteAllBytesAsync(dialogo.FileName, plantilla.Contenido, ct);
                Estado.Text = "Plantilla guardada.";
            }
        });
    }

    private async void Confirmar(object sender, RoutedEventArgs e)
    {
        if (_previa is { FilasOk: > 0 } previa && Window.GetWindow(this) is { } ventana
            && new ConfirmacionWindow(ventana, "Aplicar importación",
                $"Se volverá a validar el archivo. Se registrarán las filas válidas y se informarán los errores. Vista previa: {previa.FilasOk} válidas, {previa.FilasError} inválidas. ¿Continuar?").ShowDialog() == true)
        {
            await EjecutarAsync(ct => EnviarAsync(confirmar: true, ct));
        }
    }

    private void Cancelar(object sender, RoutedEventArgs e) => Limpiar();
    private async void Actualizar(object sender, RoutedEventArgs e) => await EjecutarAsync(CargarHistorialAsync);

    private void SeleccionarHistorial(object sender, SelectionChangedEventArgs e)
    {
        if (_contenido is null && Historial.SelectedItem is FilaHistorial fila)
        {
            Errores.ItemsSource = fila.Registro.Errores;
        }
    }

    private async Task EnviarAsync(bool confirmar, CancellationToken ct)
    {
        if (_contenido is not { } bytes || _nombre is not { } nombre)
        {
            return;
        }

        using var formulario = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(bytes);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        formulario.Add(archivo, "archivo", nombre);
        var resultado = await SolicitarAsync<ResultadoImportacionDto>(HttpMethod.Post,
            confirmar ? "/importacion/confirmar" : "/importacion/preview", formulario, ct);
        if (resultado is null)
        {
            return;
        }

        var filas = resultado.Importacion;
        if (confirmar)
        {
            Limpiar();
        }
        else
        {
            _previa = filas;
            Aplicar.IsEnabled = filas.FilasOk > 0;
        }

        Errores.ItemsSource = filas.Errores;
        Validas.ItemsSource = resultado.FilasValidas;
        Advertencias.ItemsSource = resultado.Advertencias;
        Estado.Text = $"{(confirmar ? "Resultado" : "Vista previa")}: {filas.FilasTotales} filas, {filas.FilasOk} válidas y {filas.FilasError} inválidas.";
        if (confirmar)
        {
            await CargarHistorialAsync(ct);
        }
    }

    private async Task CargarHistorialAsync(CancellationToken ct)
    {
        var registros = await SolicitarAsync<ImportacionDto[]>(HttpMethod.Get, "/importacion/historial", null, ct);
        Historial.ItemsSource = registros?.Select(registro => new FilaHistorial(registro)).ToArray();
    }

    private Task<T?> SolicitarAsync<T>(HttpMethod metodo, string ruta, object? contenido, CancellationToken ct)
        => DataContext is ContextoModulo contexto && contexto.Sesion is { UrlServidor: { } origen, Token: { } token }
            ? contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, contenido, ct)
            : Task.FromResult<T?>(default);

    private async Task EjecutarAsync(Func<CancellationToken, Task> operacion)
    {
        if (_vigencia is not { } vigencia || !IsEnabled)
        {
            return;
        }

        IsEnabled = false;
        try
        {
            await operacion(vigencia.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException error)
        {
            Estado.Text = error.Message;
        }
        catch (FileNotFoundException)
        {
            Estado.Text = "El archivo seleccionado ya no existe. Vuelva a seleccionarlo.";
        }
        catch (DirectoryNotFoundException)
        {
            Estado.Text = "La carpeta seleccionada ya no está disponible.";
        }
        catch (UnauthorizedAccessException)
        {
            Estado.Text = "Windows denegó la lectura del archivo. Revise sus permisos.";
        }
        catch (IOException error) when ((error.HResult & 0xFFFF) is 32 or 33)
        {
            Estado.Text = "Otro programa mantiene el archivo bloqueado para lectura. Ciérrelo o guarde una copia.";
        }
        catch (IOException)
        {
            Estado.Text = "No se pudo leer el archivo. Compruebe que esté disponible y vuelva a intentarlo.";
        }
        catch (HttpRequestException)
        {
            Estado.Text = "No se pudo comunicar con el servidor. Revise la conexión y vuelva a intentarlo.";
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void Limpiar()
    {
        _contenido = null;
        _nombre = null;
        _previa = null;
        Archivo.Text = string.Empty;
        Estado.Text = string.Empty;
        VistaPrevia.IsEnabled = false;
        Aplicar.IsEnabled = false;
        Errores.ItemsSource = null;
        Validas.ItemsSource = null;
        Advertencias.ItemsSource = null;
    }

    private sealed record FilaHistorial(ImportacionDto Registro)
    {
        public string NombreArchivo => Registro.NombreArchivo;
        public string Fecha => BajasView.FechaLocal(Registro.FechaHora);
        public int FilasOk => Registro.FilasOk;
        public int FilasError => Registro.FilasError;
    }
}
