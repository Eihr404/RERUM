using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Prestamos;
using Rerum.Desktop.Modules.Prestamos.Services;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Modules.Prestamos.Views;

internal sealed record PrestamosModulo(ContextoModulo Contexto, string Ruta);

public partial class PrestamosView : UserControl
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly ObservableCollection<FilaPrestamo> _prestamos = [];
    private ClientePrestamosApi? _cliente;
    private IAlmacenSesion? _sesion;
    private ContextoModulo? _contexto;
    private string _rutaModulo = "Préstamos";
    private string? _raizDocumentos;
    private bool _trabajadoresCargados;
    private IReadOnlyList<TrabajadorDto> _trabajadores = [];
    private bool _cargando;

    public PrestamosView()
    {
        InitializeComponent();
        Tabla.ItemsSource = _prestamos;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (IsVisible)
        {
            await InicializarAsync();
        }
    }

    private async void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            await InicializarAsync();
        }
    }

    private async Task InicializarAsync()
    {
        if (_cargando)
        {
            return;
        }

        if (_cliente is null && DataContext is PrestamosModulo modulo)
        {
            _cliente = new ClientePrestamosApi(Http, modulo.Contexto.Cliente);
            _contexto = modulo.Contexto;
            _sesion = modulo.Contexto.Sesion;
            _rutaModulo = modulo.Ruta;
            ConfigurarHora.Visibility = _sesion.UsuarioActual?.EsPresidente == true
                ? Visibility.Visible : Visibility.Collapsed;
            bool soloLectura = _sesion.UsuarioActual?.SoloLectura == true;
            bool esAdmin = _sesion.UsuarioActual?.Rol == "r_admin";
            PanelCrear.IsEnabled = !soloLectura;
            Aprobar.Visibility = Rechazar.Visibility = esAdmin && !soloLectura ? Visibility.Visible : Visibility.Collapsed;
            Devolver.IsEnabled = Documentos.IsEnabled = !soloLectura;
        }

        if (_cliente is null || _sesion is null)
        {
            Mensaje.Text = "Inicie sesión para consultar los préstamos.";
            return;
        }

        _cargando = true;
        try
        {
            if (!_trabajadoresCargados)
            {
                _trabajadores = await new ClienteTrabajadoresApi(_contexto!.Cliente)
                    .ListarAsync(ObtenerUrl(), ObtenerToken(), null, null, true);
                _trabajadoresCargados = true;
            }

            bool esDevoluciones = _rutaModulo == "Devoluciones";
            PanelCrear.Visibility = esDevoluciones ? Visibility.Collapsed : Visibility.Visible;
            Titulo.Text = esDevoluciones ? "Devoluciones" : "Préstamos";
            bool atrasado = FiltroEstado.SelectedIndex == 2;
            string? estado = atrasado ? "atrasado" : FiltroEstado.SelectedIndex == 3 ? "finalizado" : null;
            DateOnly? desde = DateOnly.TryParseExact(FiltroDesde.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly d) ? d : null;
            DateOnly? hasta = DateOnly.TryParseExact(FiltroHasta.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly h) ? h : null;
            int? trabajador = int.TryParse(FiltroTrabajador.Text, out int idTrabajador) ? idTrabajador : null;
            int? categoria = int.TryParse(FiltroCategoria.Text, out int idCategoria) ? idCategoria : null;
            IReadOnlyList<PrestamoDto> datos = await _cliente.ListarAsync(
                ObtenerUrl(), ObtenerToken(), estado, trabajador, FiltroCodigo.Text, desde, hasta, categoria);
            _prestamos.Clear();
            foreach (PrestamoDto prestamo in datos.Where(p => !atrasado || p.EstaAtrasado))
            {
                if (FiltroEstado.SelectedIndex == 3 && prestamo.FechaHoraDevolucion is null)
                {
                    continue;
                }

                if (FiltroEstado.SelectedIndex == 1 && (prestamo.FechaHoraDevolucion is not null || prestamo.EstadoAprobacion == "RECHAZADA"))
                {
                    continue;
                }

                if (esDevoluciones && prestamo.FechaHoraDevolucion is not null)
                {
                    continue;
                }

                _prestamos.Add(new FilaPrestamo(prestamo));
            }

            Mensaje.Text = $"{_prestamos.Count} préstamo(s). Los filtros de fecha usan AAAA-MM-DD.";
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException or FormatException or System.Text.Json.JsonException)
        {
            Mensaje.Text = ex.Message;
        }
        finally { _cargando = false; }
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e) => await InicializarAsync();

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        if (_trabajadores.Count == 0)
        {
            Mensaje.Text = "No hay trabajadores activos disponibles para registrar un préstamo.";
            return;
        }

        Window dialogo = new()
        {
            Title = "Registrar préstamo",
            Width = 520,
            Height = 400,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            ResizeMode = ResizeMode.NoResize
        };
        StackPanel formulario = new() { Margin = new Thickness(18) };
        formulario.Children.Add(new TextBlock { Text = "Trabajador activo", Margin = new Thickness(0, 0, 0, 5) });
        ComboBox trabajador = new() { ItemsSource = _trabajadores, DisplayMemberPath = "Nombres", SelectedValuePath = "Id", SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 12) };
        formulario.Children.Add(trabajador);
        formulario.Children.Add(new TextBlock { Text = "Códigos de barras (un código por línea; el lector puede escanearlos)", Margin = new Thickness(0, 0, 0, 5) });
        TextBox codigos = new() { AcceptsReturn = true, MinHeight = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(codigos, "Códigos de activos del préstamo");
        formulario.Children.Add(codigos);
        formulario.Children.Add(new TextBlock { Text = "Límite alternativo ISO 8601 (opcional). Si se deja vacío, aplica la hora configurada.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 5) });
        TextBox limiteTexto = new() { ToolTip = "Ejemplo: 2026-12-08T17:30:00-05:00" };
        formulario.Children.Add(limiteTexto);
        Button registrar = new() { Content = "Registrar solicitud", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(16, 6, 16, 6), Style = (Style)FindResource("BotonPrimario") };
        registrar.Click += (_, _) => dialogo.DialogResult = true;
        formulario.Children.Add(registrar);
        dialogo.Content = formulario;
        if (dialogo.ShowDialog() != true)
        {
            return;
        }

        string[] codigosLista = codigos.Text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (trabajador.SelectedValue is not int id || codigosLista.Length == 0)
        {
            Mensaje.Text = "Seleccione un trabajador e ingrese al menos un código de activo.";
            return;
        }

        DateTimeOffset? limite = null;
        if (!string.IsNullOrWhiteSpace(limiteTexto.Text))
        {
            if (!DateTimeOffset.TryParse(limiteTexto.Text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTimeOffset fecha))
            {
                Mensaje.Text = "La fecha límite debe ser una fecha ISO 8601 válida.";
                return;
            }
            limite = fecha;
        }

        try
        {
            await Cliente().CrearAsync(ObtenerUrl(), ObtenerToken(), new CrearPrestamoRequest
            {
                IdTrabajador = id,
                FechaHoraLimite = limite,
                Detalles = codigosLista.Select(codigo => new DetallePrestamoRequest { CodigoBarras = codigo }).ToArray()
            });
            Mensaje.Text = "Préstamo registrado.";
            await InicializarAsync();
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException or System.Text.Json.JsonException) { Mensaje.Text = ex.Message; }
    }

    private async void Aprobar_Click(object sender, RoutedEventArgs e) => await EjecutarSeleccionadoAsync("aprobar");

    private async void Rechazar_Click(object sender, RoutedEventArgs e)
    {
        string motivo = PedirTexto("Motivo del rechazo", "Indique el motivo para dejar trazabilidad:");
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return;
        }

        await EjecutarSeleccionadoAsync("rechazar", new { motivo });
    }

    private async void Devolver_Click(object sender, RoutedEventArgs e)
    {
        if (Tabla.SelectedItem is not FilaPrestamo fila) { Mensaje.Text = "Seleccione un préstamo."; return; }
        Window dialogo = new()
        {
            Title = "Confirmar devolución",
            Width = 460,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            ResizeMode = ResizeMode.NoResize
        };
        StackPanel formulario = new() { Margin = new Thickness(18) };
        formulario.Children.Add(new TextBlock
        {
            Text = $"¿Confirmar la devolución de los activos de {fila.Dto.Trabajador}?\n{fila.Resumen}",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });
        formulario.Children.Add(new TextBlock { Text = "Fecha y hora ISO 8601 (opcional; vacío registra ahora):" });
        TextBox fecha = new() { Margin = new Thickness(0, 6, 0, 12), ToolTip = "Ejemplo: 2026-12-08T16:45:00-05:00" };
        formulario.Children.Add(fecha);
        Button confirmar = new() { Content = "Confirmar devolución", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(14, 6, 14, 6), Style = (Style)FindResource("BotonPrimario") };
        confirmar.Click += (_, _) => dialogo.DialogResult = true;
        formulario.Children.Add(confirmar);
        dialogo.Content = formulario;
        if (dialogo.ShowDialog() != true)
        {
            return;
        }

        DateTimeOffset? fechaHora = null;
        if (!string.IsNullOrWhiteSpace(fecha.Text))
        {
            if (!DateTimeOffset.TryParse(fecha.Text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTimeOffset indicada))
            {
                Mensaje.Text = "La fecha de devolución debe ser ISO 8601 válida.";
                return;
            }
            fechaHora = indicada;
        }

        await EjecutarSeleccionadoAsync("devolver", new DevolucionPrestamoRequest { FechaHora = fechaHora });
    }

    private async Task EjecutarSeleccionadoAsync(string accion, object? datos = null)
    {
        if (Tabla.SelectedItem is not FilaPrestamo fila) { Mensaje.Text = "Seleccione un préstamo."; return; }
        try
        {
            await Cliente().EjecutarAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, accion, datos);
            Mensaje.Text = accion == "devolver" ? "Devolución registrada." : $"Solicitud {accion} completada.";
            await InicializarAsync();
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException or System.Text.Json.JsonException) { Mensaje.Text = ex.Message; }
    }

    private async void CambiarHora_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            HoraLimitePrestamoDto hora = await Cliente().HoraAsync(ObtenerUrl(), ObtenerToken());
            string nueva = PedirTexto("Hora límite de préstamo", $"Hora actual: {hora.Hora}. Ingrese HH:mm:");
            if (string.IsNullOrWhiteSpace(nueva))
            {
                return;
            }

            HoraLimitePrestamoDto guardada = await Cliente().CambiarHoraAsync(ObtenerUrl(), ObtenerToken(), nueva);
            Mensaje.Text = $"Hora límite actualizada a {guardada.Hora}.";
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException) { Mensaje.Text = ex.Message; }
    }

    private async void Documentos_Click(object sender, RoutedEventArgs e)
    {
        if (Tabla.SelectedItem is not FilaPrestamo fila) { Mensaje.Text = "Seleccione un préstamo."; return; }
        try
        {
            IReadOnlyList<DocumentoDto> docs = await Cliente().DocumentosAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, false);
            if (docs.Count == 0)
            {
                if (!SolicitarRaizDocumentos())
                {
                    return;
                }

                OpenFileDialog selector = new() { Title = "Seleccione el documento (solo se guardará su ruta)", CheckFileExists = true, InitialDirectory = _raizDocumentos };
                if (selector.ShowDialog(Window.GetWindow(this)) != true)
                {
                    return;
                }

                string rutaRelativa = ObtenerRutaRelativa(selector.FileName);
                await Cliente().GuardarDocumentoAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id,
                    new CrearDocumentoRequest { IdPrestamo = fila.Dto.Id, NombreArchivo = Path.GetFileName(selector.FileName), Ruta = rutaRelativa });
                Mensaje.Text = "Ruta de documento registrada; el archivo no se copió al servidor.";
                return;
            }

            IReadOnlyList<DocumentoDto> verificados = await Cliente().DocumentosAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, true);
            DocumentoDto documento = verificados[0];
            MessageBox.Show(Window.GetWindow(this), $"{documento.NombreArchivo}\nEstado: {documento.Estado}\nRuta: {documento.Ruta}", "Documento del préstamo", MessageBoxButton.OK, MessageBoxImage.Information);
            if (SolicitarRaizDocumentos() && documento.Estado == "DISPONIBLE")
            {
                string rutaCompleta = ResolverRutaSegura(documento.Ruta);
                if (File.Exists(rutaCompleta) && ExtensionPermitida(rutaCompleta))
                {
                    Process.Start(new ProcessStartInfo(rutaCompleta) { UseShellExecute = true });
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{rutaCompleta}\"") { UseShellExecute = true });
                }
                else
                {
                    Mensaje.Text = "El documento no existe en la carpeta compartida seleccionada o su extensión no está permitida.";
                }
            }

            if (MessageBox.Show(Window.GetWindow(this), "¿Desea actualizar la ruta registrada?", "Actualizar documento", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                OpenFileDialog selector = new() { Title = "Seleccione la nueva ubicación", CheckFileExists = true };
                if (selector.ShowDialog(Window.GetWindow(this)) == true)
                {
                    string rutaRelativa = ObtenerRutaRelativa(selector.FileName);
                    await Cliente().ActualizarDocumentoAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, documento.Id,
                        new ActualizarRutaDocumentoRequest { NombreArchivo = Path.GetFileName(selector.FileName), Ruta = rutaRelativa });
                    Mensaje.Text = "Ruta actualizada.";
                }
            }
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException) { Mensaje.Text = ex.Message; }
    }

    private bool SolicitarRaizDocumentos()
    {
        if (!string.IsNullOrWhiteSpace(_raizDocumentos) && Directory.Exists(_raizDocumentos))
        {
            return true;
        }

        string raiz = PedirTexto("Carpeta compartida de documentos", "Ingrese la ruta UNC configurada en Archivos:Documentos del servidor:");
        if (string.IsNullOrWhiteSpace(raiz) || !raiz.StartsWith("\\\\", StringComparison.Ordinal) || !Directory.Exists(raiz))
        {
            Mensaje.Text = "La carpeta compartida debe ser una ruta UNC accesible, igual a la configurada en el servidor.";
            return false;
        }

        _raizDocumentos = Path.GetFullPath(raiz);
        return true;
    }

    private string ObtenerRutaRelativa(string ruta)
    {
        string completa = Path.GetFullPath(ruta);
        string raiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_raizDocumentos!));
        if (!completa.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El archivo seleccionado debe estar dentro de la carpeta compartida configurada.");
        }

        return Path.GetRelativePath(raiz, completa).Replace('\\', '/');
    }

    private string ResolverRutaSegura(string rutaRelativa)
    {
        string raiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_raizDocumentos!));
        string completa = Path.GetFullPath(Path.Combine(raiz, rutaRelativa.Replace('/', Path.DirectorySeparatorChar)));
        if (!completa.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("La ruta queda fuera de la carpeta compartida.");
        }

        return completa;
    }

    private static bool ExtensionPermitida(string ruta)
        => new[] { ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".doc", ".docx", ".xls", ".xlsx" }
            .Contains(Path.GetExtension(ruta), StringComparer.OrdinalIgnoreCase);

    private static string PedirTexto(string titulo, string indicacion)
    {
        Window ventana = new() { Title = titulo, Width = 440, Height = 170, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
        StackPanel panel = new() { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = indicacion, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        TextBox campo = new() { Margin = new Thickness(0, 0, 0, 10) }; panel.Children.Add(campo);
        Button aceptar = new() { Content = "Aceptar", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(16, 5, 16, 5) };
        aceptar.Click += (_, _) => ventana.DialogResult = true; panel.Children.Add(aceptar); ventana.Content = panel;
        return ventana.ShowDialog() == true ? campo.Text.Trim() : string.Empty;
    }

    private ClientePrestamosApi Cliente() => _cliente ?? throw new InvalidOperationException("La vista aún no se ha inicializado.");
    private Uri ObtenerUrl() => _sesion?.UrlServidor ?? throw new InvalidOperationException("No hay servidor configurado.");
    private string ObtenerToken() => _sesion?.Token ?? throw new InvalidOperationException("La sesión ya no está disponible.");

    private sealed record FilaPrestamo(PrestamoDto Dto)
    {
        public int Id => Dto.Id;
        public string Trabajador => Dto.Trabajador;
        public string Resumen => string.Join(", ", Dto.Detalles.Select(d => $"{d.Producto} ({d.CodigoBarras})"));
        public DateTimeOffset FechaHoraSalida => Dto.FechaHoraSalida;
        public DateTimeOffset FechaHoraLimite => Dto.FechaHoraLimite;
        public string EstadoPrestamo => Dto.EstaAtrasado ? "ATRASADO" : Dto.EstadoPrestamo;
        public string EstadoAprobacion => Dto.EstadoAprobacion;
    }
}
