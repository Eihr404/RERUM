using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal sealed class ComprasView : UserControl, IDisposable
{
    private static readonly string[] Estados = ["Todos", "PENDIENTE", "APROBADA", "RECHAZADA", "ANULADA"];
    private static readonly string[] Decisiones = ["Aprobar", "Rechazar"];
    private readonly int? _proveedor;
    private CancellationTokenSource? _vigencia;

    public ComprasView() : this(null) { }

    internal ComprasView(int? proveedor)
    {
        _proveedor = proveedor;
        Loaded += Cargar;
        Unloaded += (_, _) => Dispose();
    }

    private async void Cargar(object sender, RoutedEventArgs e)
    {
        if (_vigencia is not null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _vigencia = new();
        CancellationToken ct = _vigencia.Token;
        var cliente = new ClienteAdquisiciones(contexto);
        var panel = new StackPanel();
        var filtros = new WrapPanel();
        var numero = Campo(filtros, "Compra n.º", Texto(10));
        numero.Width = 70;
        var estado = Campo(filtros, "Estado", new ComboBox
        {
            ItemsSource = Estados,
            SelectedIndex = 0
        });
        var desde = Campo(filtros, "Desde", new DatePicker());
        var hasta = Campo(filtros, "Hasta", new DatePicker());
        var tabla = Tabla(("Compra", "Id"), ("Proveedor", "Proveedor"), ("Fecha", "Fecha"), ("Estado", "Estado"), ("Monto", "Monto"));
        var mensaje = new TextBlock { TextWrapping = TextWrapping.Wrap };
        int pagina = 1;
        int total = 0;
        bool ocupado = false;
        bool escritura = _proveedor is null && contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false };
        filtros.Children.Add(Boton("Buscar", async (_, _) => await ConsultarAsync(1)));
        if (escritura)
        {
            filtros.Children.Add(Boton("Nueva compra", async (_, _) =>
            {
                if (ct.IsCancellationRequested || Window.GetWindow(this) is not { } owner)
                {
                    return;
                }

                var ventana = FormularioCompra.Crear(owner, contexto, cliente, ct);
                if (ventana.ShowDialog() == true)
                {
                    await ConsultarAsync(1);
                }
            }, "BotonPrimario"));
        }

        filtros.Children.Add(Boton("Detalle", async (_, _) =>
        {
            if (tabla.SelectedItem is not CompraDto seleccion || ocupado || Window.GetWindow(this) is not { } owner)
            {
                return;
            }

            ocupado = true;
            bool actualizada = false;
            try
            {
                var detalle = await cliente.DetalleCompraAsync(seleccion.Id, ct);
                ct.ThrowIfCancellationRequested();
                actualizada = MostrarDetalle(owner, detalle, escritura, contexto, cliente, ct);
            }
            catch (ApiClienteException error)
            {
                mensaje.Text = error.Message;
            }
            catch (OperationCanceledException)
            {
                mensaje.Text = "Consulta cancelada.";
            }
            finally
            {
                ocupado = false;
            }

            if (actualizada)
            {
                await ConsultarAsync(pagina);
            }
        }));
        panel.Children.Add(filtros);
        panel.Children.Add(tabla);
        panel.Children.Add(mensaje);
        var paginas = new WrapPanel();
        paginas.Children.Add(Boton("Anterior", async (_, _) => { if (pagina > 1) { await ConsultarAsync(pagina - 1); } }));
        paginas.Children.Add(Boton("Siguiente", async (_, _) => { if (pagina < total) { await ConsultarAsync(pagina + 1); } }));
        panel.Children.Add(paginas);
        Content = panel;
        await ConsultarAsync(1);

        async Task ConsultarAsync(int destino)
        {
            if (ocupado || ct.IsCancellationRequested)
            {
                return;
            }

            if (!EnteroOpcional(numero.Text, out int? id) || desde.SelectedDate > hasta.SelectedDate)
            {
                mensaje.Text = "Especifique un número de compra y un intervalo válidos.";
                return;
            }

            ocupado = true;
            mensaje.Text = "Cargando compras…";
            try
            {
                string filtro = estado.SelectedIndex > 0 ? (string)estado.SelectedItem : "";
                var resultado = await cliente.ComprasAsync(_proveedor, filtro, id,
                    desde.SelectedDate is DateTime inicio ? DateOnly.FromDateTime(inicio) : null,
                    hasta.SelectedDate is DateTime fin ? DateOnly.FromDateTime(fin) : null, destino, ct);
                tabla.ItemsSource = resultado.Elementos;
                pagina = resultado.Pagina;
                total = resultado.TotalPaginas;
                mensaje.Text = resultado.Total == 0 ? "No hay compras para estos filtros."
                    : string.Create(CultureInfo.CurrentCulture, $"Página {pagina} de {total}");
            }
            catch (ApiClienteException error)
            {
                mensaje.Text = error.Message;
            }
            catch (OperationCanceledException)
            {
                mensaje.Text = "Consulta cancelada.";
            }
            finally
            {
                ocupado = false;
            }
        }
    }

    internal static bool MostrarDetalle(Window owner, CompraDto compra, bool escritura, ContextoModulo contexto, ClienteAdquisiciones cliente, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, string.Create(CultureInfo.CurrentCulture, $"Compra {compra.Id}"));
        ventana.Cuerpo.Children.Add(new TextBlock
        {
            Text = string.Create(CultureInfo.CurrentCulture,
                $"{compra.Proveedor} · {compra.Fecha:d} · {compra.Estado} · Total: {compra.Monto:N2}\nRegistro: {compra.IdAdmin} · Autoriza: {compra.IdAutoriza}\n{compra.MotivoRechazo}")
        });
        var detalles = Tabla(("Código", "CodigoBarras"), ("Producto", "Producto"), ("Cantidad", "Cantidad"),
            ("Precio unitario", "PrecioUnitario"), ("Monto", "Monto"));
        detalles.ItemsSource = compra.Detalles;
        ventana.Cuerpo.Children.Add(detalles);
        if (escritura && compra.Estado == "PENDIENTE")
        {
            var aprobar = Campo(ventana.Cuerpo, "Decisión", new ComboBox
            {
                ItemsSource = Decisiones,
                SelectedIndex = 0
            });
            var motivo = Campo(ventana.Cuerpo, "Motivo si rechaza", Texto(300));
            ventana.AgregarAcciones("Confirmar decisión", async () =>
            {
                bool aplicar = aprobar.SelectedIndex == 0;
                if (!aplicar && string.IsNullOrWhiteSpace(motivo.Text))
                {
                    ventana.Mensaje.Text = "Ingrese el motivo del rechazo.";
                    return false;
                }

                if (aplicar)
                {
                    var productos = new ClienteProductosApi(contexto);
                    var distribuciones = new List<(DetalleCompraDto Linea, DetalleProductoDto Producto)>();
                    foreach (var linea in compra.Detalles)
                    {
                        var producto = await productos.DetalleAsync(linea.CodigoBarras, ct);
                        if (producto.Tallas.Count > 0)
                        {
                            distribuciones.Add((linea, producto));
                        }
                    }

                    if (distribuciones.Count > 0)
                    {
                        var tallas = await cliente.TallasAsync(ct);
                        ct.ThrowIfCancellationRequested();
                        var editor = DistribuirCompraPorTallas.Crear(ventana, distribuciones, tallas,
                            datos => cliente.ResolverAsync(compra.Id, true, null, datos, ct));
                        return editor.ShowDialog() == true;
                    }
                }

                string mensaje = aplicar ? "Se ingresarán las cantidades al inventario." : "La compra se rechazará sin ingresar existencias.";
                if (new Views.ConfirmacionWindow(ventana, "Resolver compra", mensaje).ShowDialog() != true)
                {
                    return false;
                }

                await cliente.ResolverAsync(compra.Id, aplicar, motivo.Text, ct);
                return true;
            });
        }
        else
        {
            ventana.AgregarAcciones("Cerrar");
        }

        return ventana.ShowDialog() == true;
    }

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        GC.SuppressFinalize(this);
    }
}
