using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Rerum.Contracts.Documentos;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.Modules.Movimientos;

internal sealed class SelectorDocumento : StackPanel
{
    private const int MaximoBytes = 10 * 1024 * 1024;
    private const string Filtro = "Documentos admitidos|*.pdf;*.png;*.jpg;*.jpeg;*.webp;*.doc;*.docx;*.xls;*.xlsx";
    private readonly TextBlock _estado = new() { Text = "Sin documento", TextWrapping = TextWrapping.Wrap };
    private readonly Button _retirar;
    private FileInfo? _elegido;
    private Guid _idCarga;

    internal SelectorDocumento(Window owner)
    {
        var acciones = new WrapPanel();
        acciones.Children.Add(ControlesAdquisiciones.Boton("Seleccionar archivo", (_, _) =>
        {
            var dialogo = new OpenFileDialog { Filter = Filtro, CheckFileExists = true };
            if (dialogo.ShowDialog(owner) == true)
            {
                try
                {
                    Elegir(dialogo.FileName);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ApiClienteException)
                {
                    _estado.Text = ex is ApiClienteException ? ex.Message : "No se pudo acceder al archivo.";
                }
            }
        }));
        _retirar = ControlesAdquisiciones.Boton("Retirar archivo", (_, _) => Retirar());
        _retirar.IsEnabled = false;
        acciones.Children.Add(_retirar);
        Children.Add(acciones);
        Children.Add(_estado);
    }

    internal string? Nombre => _elegido?.Name;

    internal void Elegir(string ruta)
    {
        var archivo = new FileInfo(ruta);
        if (!archivo.Exists || archivo.Length is <= 0 or > MaximoBytes)
        {
            throw new ApiClienteException("El archivo debe existir y pesar hasta 10 MiB.");
        }

        _elegido = archivo;
        _idCarga = Guid.NewGuid();
        _retirar.IsEnabled = true;
        _estado.Text = $"{archivo.Name} · {archivo.Length:N0} bytes · Listo para adjuntar";
    }

    internal void Retirar()
    {
        _elegido = null;
        _retirar.IsEnabled = false;
        _estado.Text = "Sin documento";
    }

    internal async Task<ArchivoDocumentoDto?> LeerAsync(CancellationToken ct)
    {
        if (_elegido is not { } archivo)
        {
            return null;
        }

        try
        {
            await using var flujo = archivo.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
            if (flujo.Length is <= 0 or > MaximoBytes)
            {
                throw new ApiClienteException("El tamaño del archivo cambió. Selecciónelo de nuevo.");
            }

            var bytes = new byte[(int)flujo.Length];
            await flujo.ReadExactlyAsync(bytes, ct);
            return new ArchivoDocumentoDto(archivo.Name, bytes, _idCarga);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ApiClienteException("No se pudo leer el archivo seleccionado.", ex);
        }
    }

    internal static async Task AbrirAsync(Window owner, ArchivoDocumentoDto archivo, CancellationToken ct)
    {
        string nombre = Path.GetFileName(archivo.Nombre);
        if (nombre != archivo.Nombre || string.IsNullOrWhiteSpace(nombre))
        {
            throw new ApiClienteException("El nombre devuelto por el servidor no es válido.");
        }

        var destino = new SaveFileDialog { FileName = nombre, Filter = Filtro, OverwritePrompt = true };
        if (destino.ShowDialog(owner) != true)
        {
            return;
        }

        if (!string.Equals(Path.GetExtension(nombre), Path.GetExtension(destino.FileName), StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiClienteException("Conserve la extensión validada del archivo.");
        }

        await File.WriteAllBytesAsync(destino.FileName, archivo.Contenido, ct);
        if (OperatingSystem.IsWindows())
        {
            await File.WriteAllTextAsync(destino.FileName + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", ct);
        }

        if (MessageBox.Show(owner, "¿Abrir el archivo guardado con la aplicación predeterminada?",
            "Documento", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            using var proceso = Process.Start(new ProcessStartInfo(destino.FileName) { UseShellExecute = true });
        }
    }
}
