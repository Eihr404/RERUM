using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Prestamos;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Movimientos;
using Rerum.Desktop.Modules.Prestamos.Services;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Modules.Prestamos.Views;

internal sealed record PrestamosModulo(ContextoModulo Contexto, string Ruta, string? EstadoInicial = null);

public partial class PrestamosView : UserControl, IDisposable
{
    private static readonly string[] ModalidadesRegistro = ["Autorizar y registrar", "Enviar al administrador"];
    private CancellationTokenSource? _activacion;
    private readonly ObservableCollection<FilaPrestamo> _prestamos = [];
    private ClientePrestamosApi? _cliente;
    private IAlmacenSesion? _sesion;
    private ContextoModulo? _contexto;
    private string _rutaModulo = "Préstamos";
    private bool _trabajadoresCargados;
    private IReadOnlyList<TrabajadorDto> _trabajadores = [];
    private bool _cargando;

    public PrestamosView()
    {
        InitializeComponent();
        Tabla.ItemsSource = _prestamos;
        Unloaded += (_, _) => Dispose();
    }

    public void Dispose()
    {
        _activacion?.Cancel();
        _activacion?.Dispose();
        _activacion = null;
        GC.SuppressFinalize(this);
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
            _cliente = new ClientePrestamosApi(modulo.Contexto.Cliente);
            _contexto = modulo.Contexto;
            _sesion = modulo.Contexto.Sesion;
            _rutaModulo = modulo.Ruta;
            if (modulo.EstadoInicial == "ATRASADO")
            {
                FiltroEstado.SelectedIndex = 2;
            }
            ConfigurarHora.Visibility = _sesion.UsuarioActual?.EsPresidente == true
                ? Visibility.Visible : Visibility.Collapsed;
            bool soloLectura = _sesion.UsuarioActual?.SoloLectura == true;
            bool esAdmin = _sesion.UsuarioActual?.Rol == "r_admin";
            PanelCrear.IsEnabled = !soloLectura;
            bool esDevoluciones = _rutaModulo == "Devoluciones";
            PanelCrear.Visibility = esDevoluciones ? Visibility.Collapsed : Visibility.Visible;
            Titulo.Text = esDevoluciones ? "Devoluciones" : "Préstamos";
            DescripcionModulo.Text = esDevoluciones ? "Registre devoluciones y consulte su historial."
                : "Registre activos, gestione aprobaciones y consulte el historial.";
            Aprobar.Visibility = Rechazar.Visibility = esAdmin && !soloLectura && !esDevoluciones
                ? Visibility.Visible : Visibility.Collapsed;
            Devolver.Visibility = esDevoluciones ? Visibility.Visible : Visibility.Collapsed;
            ActualizarAcciones();
        }

        if (_cliente is null || _sesion is null)
        {
            Mensaje.Text = "Inicie sesión para consultar los préstamos.";
            return;
        }

        _activacion ??= new CancellationTokenSource();
        CancellationToken ct = _activacion.Token;
        _cargando = true;
        Mensaje.Text = "Consultando préstamos…";
        ActualizarAcciones();
        try
        {
            if (!_trabajadoresCargados)
            {
                _trabajadores = await new ClienteTrabajadoresApi(_contexto!.Cliente)
                    .ListarAsync(ObtenerUrl(), ObtenerToken(), null, null, true, ct);
                ct.ThrowIfCancellationRequested();
                FiltroTrabajador.ItemsSource = new[] { new TrabajadorDto { Nombres = "Todos" } }.Concat(_trabajadores);
                FiltroTrabajador.SelectedIndex = 0;
                var categorias = await new ClienteProductosApi(_contexto).CategoriasAsync(ct);
                ct.ThrowIfCancellationRequested();
                FiltroCategoria.ItemsSource = new[] { new CategoriaAreaDto { NombreArea = "Todas" } }.Concat(categorias);
                FiltroCategoria.SelectedIndex = 0;
                _trabajadoresCargados = true;
            }

            bool esDevoluciones = _rutaModulo == "Devoluciones";
            bool atrasado = FiltroEstado.SelectedIndex == 2;
            string? estado = atrasado ? "atrasado" : FiltroEstado.SelectedIndex == 3 ? "finalizado" : null;
            DateOnly? desde = FiltroDesde.SelectedDate is { } inicio ? DateOnly.FromDateTime(inicio) : null;
            DateOnly? hasta = FiltroHasta.SelectedDate is { } fin ? DateOnly.FromDateTime(fin) : null;
            int? trabajador = FiltroTrabajador.SelectedValue is int idTrabajador && idTrabajador > 0 ? idTrabajador : null;
            int? categoria = FiltroCategoria.SelectedValue is int idCategoria && idCategoria > 0 ? idCategoria : null;
            IReadOnlyList<PrestamoDto> datos = await _cliente.ListarAsync(
                ObtenerUrl(), ObtenerToken(), estado, trabajador, FiltroCodigo.Text, desde, hasta, categoria, ct);
            ct.ThrowIfCancellationRequested();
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

                if (esDevoluciones && (prestamo.EstadoAprobacion != "APROBADA"
                    || (FiltroEstado.SelectedIndex != 3 && (prestamo.FechaHoraDevolucion is not null || prestamo.EstadoPrestamo == "FINALIZADO"))))
                {
                    continue;
                }

                _prestamos.Add(new FilaPrestamo(prestamo));
            }

            Mensaje.Text = _prestamos.Count == 0
                ? (esDevoluciones ? "No hay préstamos para devolver o consultar con estos filtros." : "No se encontraron préstamos.")
                : $"{_prestamos.Count} préstamo(s).";
        }
        catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException or InvalidOperationException or FormatException or System.Text.Json.JsonException)
        {
            Mensaje.Text = ex.Message;
        }
        finally
        {
            _cargando = false;
            ActualizarAcciones();
        }
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e) => await InicializarAsync();

    private async void Crear_Click(object sender, RoutedEventArgs e)
    {
        if (_rutaModulo == "Devoluciones" || _contexto is not { } contexto || Window.GetWindow(this) is not { } owner)
        {
            return;
        }

        CancellationToken ct = _activacion?.Token ?? new(true);
        var dialogo = CrearFormulario(owner, contexto, Cliente(), ct);
        if (dialogo.ShowDialog() == true)
        {
            await InicializarAsync();
        }
    }

    internal static VentanaAdquisiciones CrearFormulario(Window owner, ContextoModulo contexto, ClientePrestamosApi cliente, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, "Nuevo préstamo");
        var formulario = ventana.Cuerpo;
        var trabajadores = new SelectorTrabajadores(contexto, ct);
        formulario.Children.Add(trabajadores);
        var selector = new SelectorProductos
        {
            DataContext = contexto,
            TipoRequerido = "Activo",
            EstadoRequerido = "DISPONIBLE",
            ExigirCodigoInequivoco = true,
            MaxHeight = 320
        };
        formulario.Children.Add(selector);
        var activos = new List<ProductoDto>();
        var tabla = ControlesAdquisiciones.Tabla(("Código", "CodigoBarras"), ("Activo", "Nombre"), ("Disponibilidad", "Estado"), ("Condición operativa", "EstadoOperativo"));
        tabla.Columns[0].MinWidth = 155;
        var cantidad = new TextBlock { Text = "Activos seleccionados: 0" };
        var acciones = new WrapPanel();
        acciones.Children.Add(ControlesAdquisiciones.Boton("Añadir activo", (_, _) =>
        {
            if (selector.Seleccion is not { EsActivo: true, Estado: "DISPONIBLE", CantidadActual: >= 1 } activo
                || activo.EstadoOperativo == "FUERA_DE_SERVICIO")
            {
                ventana.MostrarError("Detalles", "Seleccione un activo disponible.");
            }
            else if (activos.Any(item => string.Equals(item.CodigoBarras, activo.CodigoBarras, StringComparison.Ordinal)))
            {
                ventana.MostrarError("Detalles", "El activo ya está seleccionado.");
            }
            else
            {
                activos.Add(activo);
                ActualizarTabla();
                selector.PrepararEscaneo();
            }
        }));
        acciones.Children.Add(ControlesAdquisiciones.Boton("Retirar activo", (_, _) =>
        {
            if (tabla.SelectedItem is ProductoDto activo)
            {
                activos.Remove(activo);
                ActualizarTabla();
            }
        }));
        formulario.Children.Add(acciones);
        formulario.Children.Add(tabla);
        formulario.Children.Add(cantidad);

        var limite = new TextBlock { Text = "Consultando hora límite configurada…" };
        formulario.Children.Add(limite);
        var campos = new WrapPanel();
        formulario.Children.Add(campos);
        var fecha = ControlesAdquisiciones.Campo(campos, "Fecha alternativa (opcional)", new DatePicker());
        var hora = ControlesAdquisiciones.Campo(campos, "Hora (HH:mm)", ControlesAdquisiciones.Texto(5));
        hora.MinWidth = 70;
        bool admin = contexto.Sesion.UsuarioActual?.Rol == "r_admin";
        var modalidad = admin ? null : ControlesAdquisiciones.Campo(formulario, "Autorización",
            new ComboBox { ItemsSource = ModalidadesRegistro, SelectedIndex = 1 });
        var documento = new SelectorDocumento(ventana);
        formulario.Children.Add(documento);
        ventana.Loaded += async (_, _) =>
        {
            if (contexto.Sesion is not { UrlServidor: { } url, Token: { } token } || ct.IsCancellationRequested)
            {
                return;
            }

            try
            {
                var actual = await cliente.HoraAsync(url, token, ct);
                if (TimeOnly.TryParseExact(actual.Hora, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var configurada))
                {
                    var local = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5));
                    var fechaConfigurada = local.Date + configurada.ToTimeSpan();
                    if (fechaConfigurada <= local.DateTime)
                    {
                        fechaConfigurada = fechaConfigurada.AddDays(1);
                    }

                    limite.Text = string.Create(CultureInfo.InvariantCulture, $"Límite predeterminado: {fechaConfigurada:dd/MM/yyyy HH:mm} (Ecuador).");
                }
            }
            catch (Exception ex) when (ex is ApiClienteException or OperationCanceledException or HttpRequestException)
            {
                limite.Text = "Se aplicará la configuración del servidor al registrar.";
            }
        };

        ventana.AgregarAcciones("Registrar", async () =>
        {
            if (trabajadores.Seleccion is not { } trabajador || activos.Count == 0)
            {
                return ventana.MostrarError("Detalles", "Seleccione un trabajador y al menos un activo.");
            }

            DateTimeOffset? fechaLimite = null;
            if (fecha.SelectedDate is not null || !string.IsNullOrWhiteSpace(hora.Text))
            {
                if (fecha.SelectedDate is not { } dia || !TimeOnly.TryParseExact(hora.Text.Trim(), "HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var solicitada))
                {
                    return ventana.MostrarError("FechaHoraLimite", "Indique una fecha y una hora válida en formato HH:mm.");
                }

                fechaLimite = new DateTimeOffset(dia.Date + solicitada.ToTimeSpan(), TimeSpan.FromHours(-5));
            }

            if (contexto.Sesion is not { UrlServidor: { } url, Token: { } token })
            {
                throw new OperationCanceledException("La sesión ha terminado.");
            }

            await cliente.CrearAsync(url, token, new CrearPrestamoRequest
            {
                IdTrabajador = trabajador.Id,
                FechaHoraLimite = fechaLimite,
                AutorizarAhora = admin || modalidad?.SelectedIndex == 0,
                Archivo = await documento.LeerAsync(ct),
                Detalles = activos.Select(item => new DetallePrestamoRequest { CodigoBarras = item.CodigoBarras }).ToArray()
            }, ct);
            return true;
        });
        return ventana;

        void ActualizarTabla()
        {
            tabla.ItemsSource = activos.ToArray();
            cantidad.Text = $"Activos seleccionados: {activos.Count}";
        }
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
        if (Tabla.SelectedItem is not FilaPrestamo fila || Window.GetWindow(this) is not { } owner)
        {
            return;
        }

        try
        {
            var documentos = await Cliente().DocumentosAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, false);
            var ventana = new VentanaAdquisiciones(owner, "Documentos del préstamo");
            var tabla = ControlesAdquisiciones.Tabla(("Nombre", "NombreArchivo"), ("Estado", "Estado"));
            tabla.ItemsSource = documentos;
            ventana.Cuerpo.Children.Add(tabla);
            ventana.Cuerpo.Children.Add(ControlesAdquisiciones.Boton("Abrir archivo", async (_, _) =>
            {
                if (tabla.SelectedItem is not DocumentoDto documento)
                {
                    ventana.Mensaje.Text = "Seleccione un documento.";
                    return;
                }

                try
                {
                    var archivo = await Cliente().DescargarAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, documento.Id);
                    await SelectorDocumento.AbrirAsync(ventana, archivo, CancellationToken.None);
                }
                catch (Exception ex) when (ex is ApiClienteException or IOException or UnauthorizedAccessException
                    or InvalidOperationException or HttpRequestException or OperationCanceledException or System.ComponentModel.Win32Exception)
                {
                    ventana.Mensaje.Text = ex is ApiClienteException ? ex.Message : "No se pudo abrir la evidencia.";
                }
            }));
            if (_sesion?.UsuarioActual is { SoloLectura: false })
            {
                var selector = new SelectorDocumento(ventana);
                ventana.Cuerpo.Children.Add(selector);
                ventana.AgregarAcciones("Adjuntar", async () =>
                {
                    var archivo = await selector.LeerAsync(CancellationToken.None);
                    if (archivo is null)
                    {
                        return ventana.MostrarError("Documento", "Seleccione un archivo.");
                    }

                    await Cliente().AdjuntarAsync(ObtenerUrl(), ObtenerToken(), fila.Dto.Id, archivo);
                    return true;
                });
            }
            else
            {
                ventana.AgregarAcciones("");
            }

            ventana.ShowDialog();
        }
        catch (Exception ex) when (ex is ApiClienteException or InvalidOperationException or HttpRequestException or OperationCanceledException)
        {
            Mensaje.Text = ex.Message;
        }
    }

    private void Seleccion_Cambio(object sender, SelectionChangedEventArgs e) => ActualizarAcciones();

    private void ActualizarAcciones()
    {
        var prestamo = (Tabla.SelectedItem as FilaPrestamo)?.Dto;
        bool puedeEscribir = !_cargando && _sesion?.UsuarioActual is { Activo: true, SoloLectura: false };
        bool pendiente = prestamo?.EstadoAprobacion == "PENDIENTE";
        Aprobar.IsEnabled = Rechazar.IsEnabled = _rutaModulo == "Préstamos" && puedeEscribir && _sesion?.UsuarioActual?.Rol == "r_admin" && pendiente;
        Devolver.IsEnabled = _rutaModulo == "Devoluciones" && puedeEscribir && prestamo is { EstadoAprobacion: "APROBADA", FechaHoraDevolucion: null }
            && prestamo.EstadoPrestamo is "PENDIENTE" or "ATRASADO";
        var actor = _sesion?.UsuarioActual;
        Documentos.IsEnabled = !_cargando && prestamo is not null && actor is { Activo: true }
            && (actor.Rol == "r_admin" || actor.Id == prestamo.IdAdmin);
    }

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
        public DateTimeOffset FechaHoraSalida => Dto.FechaHoraSalida.ToOffset(TimeSpan.FromHours(-5));
        public DateTimeOffset FechaHoraLimite => Dto.FechaHoraLimite.ToOffset(TimeSpan.FromHours(-5));
        public string EstadoPrestamo => Dto.EstaAtrasado ? "ATRASADO" : Dto.EstadoPrestamo;
        public string EstadoAprobacion => Dto.EstadoAprobacion;
    }
}
