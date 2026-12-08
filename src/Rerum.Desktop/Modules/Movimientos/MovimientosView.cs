using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Documentos;
using Rerum.Contracts.Movimientos;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Modules.Trabajadores.Services;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Movimientos;

internal sealed class MovimientosView : UserControl, IDisposable
{
    private static readonly string[] Tipos = ["", "SALIDA", "REPOSICION"];
    private static readonly string[] Estados = ["", "PENDIENTE", "APROBADA", "RECHAZADA"];
    private static readonly string[] Modalidades = ["Autorizar y registrar", "Enviar al administrador"];
    private static readonly string[] Decisiones = ["Aprobar", "Rechazar"];
    private CancellationTokenSource? _vigencia;

    public MovimientosView()
    {
        Loaded += Cargar;
        Unloaded += (_, _) => Dispose();
    }

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        GC.SuppressFinalize(this);
    }

    private async void Cargar(object sender, RoutedEventArgs e)
    {
        if (_vigencia is not null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _vigencia = new();
        CancellationToken ct = _vigencia.Token;
        bool escritura = contexto.Sesion.UsuarioActual is { Activo: true, SoloLectura: false };
        bool admin = escritura && contexto.Sesion.UsuarioActual?.Rol == "r_admin";
        var cuerpo = new StackPanel();
        var titulo = new TextBlock { Text = "Movimientos de inventario" };
        titulo.SetResourceReference(StyleProperty, "TituloPagina");
        cuerpo.Children.Add(titulo);
        cuerpo.Children.Add(new TextBlock { Text = "Consulte salidas, reposiciones y solicitudes de consumibles." });
        var filtros = new WrapPanel();
        var buscar = Campo(filtros, "Buscar", Texto(100));
        var codigo = Campo(filtros, "Código de producto", Texto(50));
        var trabajador = Campo(filtros, "ID trabajador", Texto(10));
        var tipo = Campo(filtros, "Tipo", new ComboBox { ItemsSource = Tipos, SelectedIndex = 0, MinWidth = 105 });
        var estado = Campo(filtros, "Estado", new ComboBox { ItemsSource = Estados, SelectedIndex = 0, MinWidth = 105 });
        var desde = Campo(filtros, "Desde", new DatePicker());
        var hasta = Campo(filtros, "Hasta", new DatePicker());
        var tabla = Tabla(("N.º", "Dto.Id"), ("Fecha", "Fecha"), ("Tipo", "Dto.Tipo"), ("Estado", "Dto.EstadoAprobacion"),
            ("Trabajador", "Dto.Trabajador"), ("Solicitante", "Dto.Admin"), ("Cantidad", "Dto.Cantidad"));
        var mensaje = new TextBlock { TextWrapping = TextWrapping.Wrap };
        int pagina = 1;
        int paginas = 0;
        bool ocupado = false;
        filtros.Children.Add(Boton("Buscar", async (_, _) => await ListarAsync(1)));
        cuerpo.Children.Add(filtros);
        var acciones = new WrapPanel();
        if (escritura)
        {
            acciones.Children.Add(Boton("Nuevo movimiento", async (_, _) =>
            {
                if (!ocupado && Window.GetWindow(this) is { } owner
                    && CrearFormulario(owner, contexto, admin, ct).ShowDialog() == true)
                {
                    await ListarAsync(1);
                }
            }, "BotonPrimario"));
        }

        acciones.Children.Add(Boton("Detalle", async (_, _) =>
        {
            if (ocupado || tabla.SelectedItem is not Fila fila || Window.GetWindow(this) is not { } owner)
            {
                return;
            }

            ocupado = true;
            bool cambio = false;
            try
            {
                string ruta = Ruta(fila.Dto.Id);
                var detalle = await EnviarAsync<MovimientoDto>(contexto, HttpMethod.Get, ruta, null, ct);
                var documentos = await EnviarAsync<DocumentoDto[]>(contexto, HttpMethod.Get, ruta + "/documentos", null, ct);
                ct.ThrowIfCancellationRequested();
                cambio = MostrarDetalle(owner, contexto, detalle, documentos, admin, ct);
            }
            catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                mensaje.Text = ex is OperationCanceledException ? "" : ex.Message;
            }
            finally
            {
                ocupado = false;
            }

            if (cambio)
            {
                await ListarAsync(pagina);
            }
        }));
        acciones.Children.Add(Boton("Anterior", async (_, _) => await ListarAsync(Math.Max(1, pagina - 1))));
        acciones.Children.Add(Boton("Siguiente", async (_, _) => await ListarAsync(Math.Max(1, Math.Min(paginas, pagina + 1)))));
        cuerpo.Children.Add(acciones);
        cuerpo.Children.Add(tabla);
        cuerpo.Children.Add(mensaje);
        Content = cuerpo;
        await ListarAsync(1);

        async Task ListarAsync(int destino)
        {
            if (ocupado || ct.IsCancellationRequested)
            {
                return;
            }

            if (!EnteroOpcional(trabajador.Text, out int? idTrabajador) || idTrabajador == 0)
            {
                mensaje.Text = "Ingrese un identificador válido de trabajador.";
                return;
            }

            ocupado = true;
            mensaje.Text = "Consultando movimientos…";
            try
            {
                string ruta = string.Create(CultureInfo.InvariantCulture,
                    $"/api/movimientos?pagina={destino}&buscar={Uri.EscapeDataString(buscar.Text)}&producto={Uri.EscapeDataString(codigo.Text)}&tipo={tipo.SelectedItem}&estado={estado.SelectedItem}")
                    + (idTrabajador.HasValue ? string.Create(CultureInfo.InvariantCulture, $"&trabajador={idTrabajador}") : "")
                    + (desde.SelectedDate is { } inicio ? string.Create(CultureInfo.InvariantCulture, $"&desde={inicio:yyyy-MM-dd}") : "")
                    + (hasta.SelectedDate is { } fin ? string.Create(CultureInfo.InvariantCulture, $"&hasta={fin:yyyy-MM-dd}") : "");
                var datos = await EnviarAsync<RespuestaPaginada<MovimientoDto>>(contexto, HttpMethod.Get, ruta, null, ct);
                ct.ThrowIfCancellationRequested();
                pagina = destino;
                paginas = datos.TotalPaginas;
                tabla.ItemsSource = datos.Elementos.Select(item => new Fila(item)).ToArray();
                mensaje.Text = datos.Total == 0 ? "No se encontraron movimientos." : $"Página {pagina} de {paginas}.";
            }
            catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                mensaje.Text = ex is OperationCanceledException ? "" : ex.Message;
            }
            finally
            {
                ocupado = false;
            }
        }
    }

    internal static VentanaAdquisiciones CrearFormulario(Window owner, ContextoModulo contexto, bool admin, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, "Nuevo movimiento");
        var panel = ventana.Cuerpo;
        var tipo = Campo(panel, "Operación", new ComboBox { ItemsSource = Tipos.Skip(1), SelectedIndex = 0 });
        var modalidad = admin ? null : Campo(panel, "Autorización", new ComboBox { ItemsSource = Modalidades, SelectedIndex = 1 });
        var directorio = new SelectorTrabajadores(contexto, ct);
        panel.Children.Add(directorio);
        var producto = new SelectorProductos
        {
            DataContext = contexto,
            TipoRequerido = "Consumible",
            EstadoRequerido = "DISPONIBLE",
            ExigirCodigoInequivoco = true,
            MaxHeight = 310
        };
        panel.Children.Add(producto);
        var tabla = Tabla(("Código", "Solicitud.CodigoBarras"), ("Producto", "Nombre"), ("Modalidad", "Modalidad"),
            ("Medida", "Medida"), ("Cantidad", "Solicitud.Cantidad"), ("Tallas", "Tallas"));
        tabla.Columns[0].MinWidth = 155;
        var lineas = new List<Linea>();
        var total = new TextBlock { Text = "Productos seleccionados: 0", FontWeight = FontWeights.Bold };
        var botones = new WrapPanel();
        botones.Children.Add(Boton("Añadir producto", async (_, _) => await EditarAsync(null)));
        botones.Children.Add(Boton("Editar línea", async (_, _) =>
        {
            if (tabla.SelectedItem is Linea item)
            {
                await EditarAsync(item);
            }
        }));
        botones.Children.Add(Boton("Quitar línea", (_, _) =>
        {
            if (tabla.SelectedItem is Linea item)
            {
                lineas.Remove(item);
                Actualizar();
            }
        }));
        panel.Children.Add(botones);
        panel.Children.Add(tabla);
        panel.Children.Add(total);
        var documento = new SelectorDocumento(ventana);
        panel.Children.Add(documento);
        ventana.VincularError("IdTrabajador", directorio.Tabla);
        ventana.Mensaje.SetResourceReference(TextBlock.ForegroundProperty, "Error");
        ventana.AgregarAcciones("Registrar", async () =>
        {
            if (directorio.Seleccion is not { } persona)
            {
                return ventana.MostrarError("IdTrabajador", "Seleccione un trabajador activo.");
            }

            if (lineas.Count == 0)
            {
                return ventana.MostrarError("Detalles", "Añada al menos un consumible.");
            }

            bool directa = admin || modalidad?.SelectedIndex == 0;
            if (MessageBox.Show(ventana, directa ? "¿Autorizar y aplicar este movimiento al inventario?" : "¿Registrar la solicitud pendiente?",
                "Movimientos", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return false;
            }

            await EnviarAsync<MovimientoDto>(contexto, HttpMethod.Post, "/api/movimientos", new CrearMovimientoRequest
            {
                IdTrabajador = persona.Id,
                Tipo = (string)tipo.SelectedItem,
                AutorizarAhora = directa,
                Archivo = await documento.LeerAsync(ct),
                Detalles = lineas.Select(item => item.Solicitud).ToArray()
            }, ct);
            return true;
        });
        return ventana;

        void Actualizar()
        {
            tabla.ItemsSource = lineas.ToArray();
            tipo.IsEnabled = lineas.Count == 0;
            if (modalidad is not null)
            {
                modalidad.IsEnabled = tipo.IsEnabled;
            }
            total.Text = $"Productos seleccionados: {lineas.Count}";
        }

        async Task EditarAsync(Linea? anterior)
        {
            string? codigo = anterior?.Solicitud.CodigoBarras ?? producto.Seleccion?.CodigoBarras;
            if (codigo is null)
            {
                ventana.MostrarError("CodigoBarras", "Seleccione un consumible.");
                return;
            }

            botones.IsEnabled = false;
            try
            {
                var detalle = await new ClienteProductosApi(contexto).DetalleAsync(codigo, ct);
                ct.ThrowIfCancellationRequested();
                bool salida = (string?)tipo.SelectedItem == "SALIDA";
                bool directa = admin || modalidad?.SelectedIndex == 0;
                if (detalle.Tallas.Count > 0 && salida && !directa)
                {
                    ventana.MostrarError("Tallas", "Las solicitudes por talla requieren un procedimiento que conserve el desglose.");
                    return;
                }

                if (detalle.Tallas.Count == 0 && detalle.Medidas.Count != 1)
                {
                    ventana.MostrarError("Cantidad", "El producto requiere conciliar su modalidad de control.");
                    return;
                }

                if (anterior is null && lineas.Any(item => item.Solicitud.CodigoBarras == codigo))
                {
                    ventana.MostrarError("CodigoBarras", "El producto ya está incluido.");
                    return;
                }

                var editor = new VentanaAdquisiciones(ventana, "Detalle del movimiento");
                editor.Cuerpo.Children.Add(new TextBlock { Text = $"{detalle.Producto.Nombre} · {codigo}\nExistencias: {detalle.Producto.CantidadActual:0.##}" });
                EditorTallasCompra? tallas = null;
                TextBox? cantidad = null;
                var estimado = new TextBlock();
                var catalogo = detalle.Tallas.Select(item => new TallaDto { Id = item.Id, Nombre = item.Nombre }).ToArray();
                if (detalle.Tallas.Count > 0 && directa)
                {
                    if (!salida)
                    {
                        catalogo = (await new ClienteAdquisiciones(contexto).TallasAsync(ct)).ToArray();
                    }

                    var vigentes = Tabla(("Talla", "Nombre"), ("Existencias", "Cantidad"));
                    vigentes.ItemsSource = detalle.Tallas;
                    editor.Cuerpo.Children.Add(vigentes);
                    tallas = new EditorTallasCompra(catalogo,
                        anterior?.Solicitud.Tallas ?? [], editor, detalle.Tallas, descuento: salida);
                    tallas.Cambio += (_, _) => MostrarEstimado(tallas.Total);
                    editor.Cuerpo.Children.Add(tallas);
                    MostrarEstimado(tallas.Total);
                }
                else
                {
                    string unidad = detalle.Tallas.Count > 0 ? "Total (las tallas se asignan al aprobar)" : detalle.Medidas[0].Nombre;
                    cantidad = Campo(editor.Cuerpo, unidad, Texto(14,
                        anterior?.Solicitud.Cantidad.ToString(CultureInfo.CurrentCulture)));
                    cantidad.TextChanged += (_, _) => MostrarEstimado(Decimal(cantidad.Text, out var valor) ? valor : 0);
                    MostrarEstimado(anterior?.Solicitud.Cantidad ?? 0);
                }

                editor.Cuerpo.Children.Add(estimado);
                editor.AgregarAcciones("Conservar línea", () =>
                {
                    decimal valor = tallas?.Total ?? 0;
                    if ((cantidad is not null && !Decimal(cantidad.Text, out valor)) || valor <= 0
                        || (salida && valor > detalle.Producto.CantidadActual)
                        || (salida && tallas is not null && valor == detalle.Producto.CantidadActual)
                        || (cantidad is not null && (detalle.Tallas.Count > 0 || string.Equals(detalle.Medidas[0].Nombre, "Unidad", StringComparison.OrdinalIgnoreCase))
                            && decimal.Truncate(valor) != valor))
                    {
                        return Task.FromResult(editor.MostrarError("Cantidad", "Revise la cantidad y las existencias disponibles."));
                    }

                    var nueva = new Linea(new DetalleMovimientoRequest
                    {
                        CodigoBarras = codigo,
                        Cantidad = valor,
                        Tallas = tallas?.ObtenerTallas() ?? []
                    }, detalle.Producto.Nombre, detalle.Tallas.Count == 0 ? "Medida" : "Tallas",
                        detalle.Medidas.Count == 0 ? "" : detalle.Medidas[0].Nombre,
                        string.Join(", ", (tallas?.ObtenerTallas() ?? []).Select(item =>
                            $"{catalogo.First(talla => talla.Id == item.IdTalla).Nombre} × {item.Cantidad}")));
                    if (anterior is null)
                    {
                        lineas.Add(nueva);
                    }
                    else
                    {
                        lineas[lineas.IndexOf(anterior)] = nueva;
                    }

                    Actualizar();
                    return Task.FromResult(true);
                });
                editor.ShowDialog();

                void MostrarEstimado(decimal valor) => estimado.Text =
                    $"Cantidad: {valor:0.##} · Existencias estimadas: {detalle.Producto.CantidadActual + (salida ? -valor : valor):0.##}";
            }
            catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                if (!ct.IsCancellationRequested)
                {
                    ventana.Mensaje.Text = ex.Message;
                }
            }
            finally
            {
                botones.IsEnabled = true;
            }
        }
    }

    private static bool MostrarDetalle(Window owner, ContextoModulo contexto, MovimientoDto detalle,
        IReadOnlyList<DocumentoDto> documentos, bool admin, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, $"Movimiento {detalle.Id}");
        ventana.Cuerpo.Children.Add(new TextBlock
        {
            Text = $"{detalle.Tipo} · {detalle.EstadoAprobacion}\nTrabajador: {detalle.Trabajador}\nSolicitante: {detalle.Admin}\nAutorizador: {detalle.Autoriza}\n{detalle.MotivoRechazo}",
            TextWrapping = TextWrapping.Wrap
        });
        var tabla = Tabla(("Código", "CodigoBarras"), ("Producto", "Producto"), ("Cantidad", "Cantidad"));
        tabla.ItemsSource = detalle.Detalles;
        ventana.Cuerpo.Children.Add(tabla);
        AgregarDocumentos(ventana, contexto, detalle.Id, documentos, admin, ct);

        if (admin && detalle.EstadoAprobacion == "PENDIENTE")
        {
            var decision = Campo(ventana.Cuerpo, "Decisión", new ComboBox { ItemsSource = Decisiones, SelectedIndex = 0 });
            var motivo = Campo(ventana.Cuerpo, "Motivo del rechazo", Texto(300));
            ventana.VincularError("motivo", motivo);
            ventana.AgregarAcciones("Confirmar decisión", async () =>
            {
                bool aprobar = decision.SelectedIndex == 0;
                if (!aprobar && string.IsNullOrWhiteSpace(motivo.Text))
                {
                    return ventana.MostrarError("motivo", "Ingrese un motivo.");
                }

                if (MessageBox.Show(ventana, aprobar ? "¿Aprobar y aplicar al inventario?" : "¿Rechazar la solicitud?",
                    "Movimientos", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return false;
                }

                string ruta = string.Create(CultureInfo.InvariantCulture,
                    $"/aprobaciones/movimientos/{detalle.Id}/{(aprobar ? "aprobar" : "rechazar")}");
                object? cuerpo = aprobar ? null : new MotivoRechazoRequest { Motivo = motivo.Text };
                if (aprobar && detalle.Tipo == "REPOSICION")
                {
                    var productos = new ClienteProductosApi(contexto);
                    var lista = new List<(DetalleMovimientoDto Linea, DetalleProductoDto Control)>();
                    foreach (var linea in detalle.Detalles)
                    {
                        var control = await productos.DetalleAsync(linea.CodigoBarras, ct);
                        if (control.Tallas.Count > 0)
                        {
                            lista.Add((linea, control));
                        }
                    }

                    if (lista.Count > 0)
                    {
                        var tallas = await new ClienteAdquisiciones(contexto).TallasAsync(ct);
                        var dialogo = new VentanaAdquisiciones(ventana, "Distribuir reposición por talla");
                        var editores = new List<(DetalleMovimientoDto Linea, EditorTallasCompra Editor)>();
                        foreach (var (linea, control) in lista)
                        {
                            dialogo.Cuerpo.Children.Add(new TextBlock { Text = $"{linea.Producto} · {linea.CodigoBarras} · Total {linea.Cantidad:0.##}" });
                            var editor = new EditorTallasCompra(tallas, [], dialogo, control.Tallas);
                            dialogo.Cuerpo.Children.Add(editor);
                            editores.Add((linea, editor));
                        }

                        dialogo.AgregarAcciones("Confirmar distribución", () => Task.FromResult(
                            editores.All(item => item.Editor.Total == item.Linea.Cantidad)
                            || dialogo.MostrarError("Tallas", "Cada distribución debe coincidir con el total de su línea.")));
                        if (dialogo.ShowDialog() != true)
                        {
                            return false;
                        }

                        cuerpo = new AprobarMovimientoRequest(editores.Select(item =>
                            new DistribucionMovimientoRequest(item.Linea.CodigoBarras, item.Editor.ObtenerTallas())).ToArray());
                    }
                }

                await EnviarAsync<object>(contexto, HttpMethod.Post, ruta, cuerpo, ct);
                return true;
            });
        }
        else
        {
            ventana.AgregarAcciones("");
        }

        return ventana.ShowDialog() == true;
    }

    private static void AgregarDocumentos(VentanaAdquisiciones ventana, ContextoModulo contexto, int id,
        IReadOnlyList<DocumentoDto> documentos, bool admin, CancellationToken ct)
    {
        if (documentos.Count == 0)
        {
            return;
        }

        var tabla = Tabla(("Documento", "NombreArchivo"), ("Estado", "Estado"));
        tabla.ItemsSource = documentos;
        ventana.Cuerpo.Children.Add(tabla);
        var acciones = new WrapPanel();
        acciones.Children.Add(Boton("Abrir archivo", async (_, _) => await MostrarAsync()));
        ventana.Cuerpo.Children.Add(acciones);
        if (admin)
        {
            acciones.Children.Add(Boton("Verificar", async (_, _) => await VerificarAsync()));
        }
        async Task MostrarAsync()
        {
            if (tabla.SelectedItem is not DocumentoDto documento)
            {
                ventana.Mensaje.Text = "Seleccione un documento.";
                return;
            }

            try
            {
                string destino = Ruta(id) + string.Create(CultureInfo.InvariantCulture, $"/documentos/{documento.Id}/contenido");
                var archivo = await EnviarAsync<ArchivoDocumentoDto>(contexto, HttpMethod.Get, destino, null, ct);
                await SelectorDocumento.AbrirAsync(ventana, archivo, ct);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception
                or ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                ventana.Mensaje.Text = "No se pudo abrir la referencia en la carpeta documental autorizada.";
            }
        }

        async Task VerificarAsync()
        {
            if (tabla.SelectedItem is not DocumentoDto documento)
            {
                ventana.Mensaje.Text = "Seleccione un documento.";
                return;
            }

            acciones.IsEnabled = false;
            try
            {
                string destino = Ruta(id) + string.Create(CultureInfo.InvariantCulture, $"/documentos/{documento.Id}");
                await EnviarAsync<DocumentoDto>(contexto, HttpMethod.Post, destino + "/verificar", null, ct);
                tabla.ItemsSource = await EnviarAsync<DocumentoDto[]>(contexto, HttpMethod.Get, Ruta(id) + "/documentos", null, ct);
                ventana.Mensaje.Text = "";
            }
            catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                ventana.Mensaje.Text = ex.Message;
            }
            finally
            {
                acciones.IsEnabled = true;
            }
        }
    }

    private static string Ruta(int id) => string.Create(CultureInfo.InvariantCulture, $"/api/movimientos/{id}");

    private static async Task<T> EnviarAsync<T>(ContextoModulo contexto, HttpMethod metodo, string ruta, object? datos, CancellationToken ct)
        where T : class
    {
        if (contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
        {
            throw new OperationCanceledException("La sesión ha terminado.");
        }

        var recibido = await contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, datos, ct);
        return recibido ?? (typeof(T) == typeof(object) ? (T)new object() : throw new ApiClienteException("Respuesta incompleta."));
    }

    private sealed record Fila(MovimientoDto Dto)
    {
        public string Fecha => Dto.FechaHora.ToOffset(TimeSpan.FromHours(-5)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    private sealed record Linea(DetalleMovimientoRequest Solicitud, string Nombre, string Modalidad, string Medida, string Tallas);
}

internal sealed class SelectorTrabajadores : StackPanel
{
    internal DataGrid Tabla { get; } = ControlesAdquisiciones.Tabla(("Identificación", "Identificacion"), ("Nombre", "Nombres"), ("Área", "AreaTrabajo"));
    internal TrabajadorDto? Seleccion => Tabla.SelectedItem as TrabajadorDto;

    internal SelectorTrabajadores(ContextoModulo contexto, CancellationToken ct)
    {
        var filtros = new WrapPanel();
        var buscar = Campo(filtros, "Nombre o identificación", Texto(100));
        buscar.MinWidth = 230;
        var area = Campo(filtros, "Área", Opciones(Array.Empty<AreaTrabajoDto>(), "Nombre", "Id"));
        area.MinWidth = 110;
        var mensaje = new TextBlock();
        var cliente = new ClienteTrabajadoresApi(contexto.Cliente);
        filtros.Children.Add(Boton("Buscar trabajador", async (_, _) => await CargarAsync(false)));
        Children.Add(filtros);
        Tabla.MinHeight = 115;
        Tabla.MaxHeight = 220;
        Tabla.Columns[0].MinWidth = 115;
        Tabla.Columns[1].Width = new DataGridLength(2, DataGridLengthUnitType.Star);
        var seleccionado = new TextBlock { Margin = new Thickness(0, 8, 0, 8), TextWrapping = TextWrapping.Wrap };
        seleccionado.SetResourceReference(StyleProperty, "TextoAuxiliar");
        Tabla.SelectionChanged += (_, _) => seleccionado.Text = Seleccion is { } item
            ? $"{item.Nombres} · {item.Identificacion} · {item.AreaTrabajo}" : "Seleccione un trabajador activo.";
        seleccionado.Text = "Seleccione un trabajador activo.";
        Children.Add(Tabla);
        Children.Add(seleccionado);
        Children.Add(mensaje);
        Loaded += async (_, _) => await CargarAsync(true);

        async Task CargarAsync(bool iniciar)
        {
            if (!filtros.IsEnabled || ct.IsCancellationRequested
                || contexto.Sesion.UrlServidor is not { } origen || contexto.Sesion.Token is not { } token)
            {
                return;
            }

            filtros.IsEnabled = false;
            try
            {
                if (iniciar)
                {
                    var areas = await cliente.ListarAreasAsync(origen, token, ct);
                    area.ItemsSource = new[] { new AreaTrabajoDto { Nombre = "Todas" } }.Concat(areas);
                    area.SelectedIndex = 0;
                }

                var trabajadores = await cliente.ListarAsync(origen, token, buscar.Text,
                    area.SelectedValue is int id && id > 0 ? id : null, true, ct);
                if (!ct.IsCancellationRequested)
                {
                    Tabla.ItemsSource = trabajadores;
                    mensaje.Text = trabajadores.Count == 0 ? "No se encontraron trabajadores activos." : "";
                }
            }
            catch (Exception ex) when (ex is ApiClienteException or HttpRequestException or OperationCanceledException)
            {
                mensaje.Text = ex is OperationCanceledException ? "" : ex.Message;
            }
            finally
            {
                filtros.IsEnabled = true;
            }
        }
    }
}
