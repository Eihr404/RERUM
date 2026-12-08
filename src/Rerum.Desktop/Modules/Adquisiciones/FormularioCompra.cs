using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.Views;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal static class FormularioCompra
{
    private static readonly string[] Tipos = ["Activo", "Consumible"];

    internal static VentanaAdquisiciones Crear(Window owner, ContextoModulo contexto, ClienteAdquisiciones cliente, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, "Registrar compra");
        var fecha = Campo(ventana.Cuerpo, "Fecha de adquisición", new DatePicker
        {
            SelectedDate = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, ZonaHorariaCliente.Ecuador).Date
        });
        ventana.Width = 900;
        ventana.Height = 730;
        var nombreProveedor = new TextBlock { Text = "Seleccione un proveedor" };
        nombreProveedor.SetResourceReference(FrameworkElement.StyleProperty, "TituloSeccion");
        var datosProveedor = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 8) };
        var tarjeta = new Border { Margin = new Thickness(0, 10, 0, 14) };
        tarjeta.SetResourceReference(FrameworkElement.StyleProperty, "Tarjeta");
        var contenidoProveedor = new DockPanel();
        var resumenProveedor = new StackPanel();
        resumenProveedor.Children.Add(nombreProveedor);
        resumenProveedor.Children.Add(datosProveedor);
        ProveedorDto? proveedor = null;
        var cambiar = Boton("Seleccionar proveedor", (sender, _) =>
        {
            using var vigencia = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var dialogo = new VentanaAdquisiciones(ventana, "Seleccionar proveedor");
            var selector = new SelectorProveedores(cliente, vigencia.Token);
            dialogo.Cuerpo.Children.Add(selector);
            dialogo.AgregarAcciones("Seleccionar", () =>
            {
                if (selector.Seleccion is not { } elegido)
                {
                    dialogo.Mensaje.Text = "Seleccione una fila.";
                    return Task.FromResult(false);
                }

                proveedor = elegido;
                nombreProveedor.Text = elegido.Nombre;
                var datos = new List<string> { $"Código: {elegido.Codigo}", $"Área: {elegido.AreaProveedor}" };
                if (elegido.LeadTimeDias is int dias)
                {
                    datos.Add(string.Create(CultureInfo.CurrentCulture, $"Entrega: {dias} días"));
                }

                if (!string.IsNullOrWhiteSpace(elegido.Telefono))
                {
                    datos.Add(elegido.Telefono);
                }

                if (!string.IsNullOrWhiteSpace(elegido.CorreoContacto))
                {
                    datos.Add(elegido.CorreoContacto);
                }

                datosProveedor.Text = string.Join(" · ", datos);
                ((Button)sender).Content = "Cambiar proveedor";
                return Task.FromResult(true);
            });
            dialogo.ShowDialog();
            vigencia.Cancel();
        });
        cambiar.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(cambiar, Dock.Right);
        contenidoProveedor.Children.Add(cambiar);
        contenidoProveedor.Children.Add(resumenProveedor);
        tarjeta.Child = contenidoProveedor;
        ventana.Cuerpo.Children.Add(tarjeta);

        var lineas = new List<FilaCompra>();
        var tabla = Tabla(("Origen", "Origen"), ("Producto", "Nombre"), ("Tipo", "Tipo"), ("Cantidad", "Cantidad"),
            ("Costo unitario", "Precio"), ("Subtotal", "Monto"));
        tabla.Height = 275;
        tabla.Columns[1].Width = new DataGridLength(1, DataGridLengthUnitType.Star);
        foreach (int columna in new[] { 3, 4, 5 })
        {
            tabla.Columns[columna].Width = 105;
        }

        var total = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        total.SetResourceReference(FrameworkElement.StyleProperty, "TituloSeccion");
        var botones = new WrapPanel();
        bool cargandoEditor = false;
        botones.Children.Add(Boton("Añadir consumible existente", async (_, _) =>
        {
            using var selector = new SelectorProductos { DataContext = contexto, TipoRequerido = "Consumible", EstadoRequerido = "DISPONIBLE", ExigirCodigoInequivoco = true };
            var dialogo = new VentanaAdquisiciones(ventana, "Seleccionar consumible");
            dialogo.Cuerpo.Children.Add(selector);
            ProductoDto? elegido = null;
            dialogo.AgregarAcciones("Seleccionar", () =>
            {
                elegido = selector.Seleccion;
                if (elegido is null)
                {
                    dialogo.Mensaje.Text = "Seleccione una fila.";
                }

                return Task.FromResult(elegido is not null);
            });
            if (dialogo.ShowDialog() == true && elegido is not null && !ct.IsCancellationRequested)
            {
                await AbrirEditorAsync(null, elegido.CodigoBarras);
            }
        }));
        botones.Children.Add(Boton("Añadir producto nuevo", async (_, _) => await AbrirEditorAsync(null, null)));
        botones.Children.Add(Boton("Editar línea", async (_, _) => await EditarSeleccionAsync()));
        tabla.MouseDoubleClick += async (_, _) => await EditarSeleccionAsync();
        botones.Children.Add(Boton("Quitar línea", (_, _) =>
        {
            if (!cargandoEditor && tabla.SelectedItem is FilaCompra item)
            {
                lineas.Remove(item);
                Refrescar();
            }
        }));

        async Task EditarSeleccionAsync()
        {
            if (tabla.SelectedItem is FilaCompra fila)
            {
                await AbrirEditorAsync(fila, fila.Datos.ProductoNuevo is null ? fila.Datos.CodigoBarras : null);
            }
        }

        async Task AbrirEditorAsync(FilaCompra? anterior, string? codigo)
        {
            if (cargandoEditor || ct.IsCancellationRequested)
            {
                return;
            }

            cargandoEditor = true;
            try
            {
                var productos = new ClienteProductosApi(contexto);
                DetalleProductoDto? existente = codigo is null ? null : await productos.DetalleAsync(codigo, ct);
                var categorias = codigo is null ? await productos.CategoriasAsync(ct) : [];
                var medidas = codigo is null ? await cliente.MedidasAsync(ct) : [];
                var tallas = codigo is null ? await cliente.TallasAsync(ct) : [];
                ct.ThrowIfCancellationRequested();
                if (!ventana.IsVisible)
                {
                    return;
                }

                var editada = EditarLinea(ventana, existente, categorias, medidas, tallas, anterior);
                if (editada is null)
                {
                    return;
                }

                if (anterior is null)
                {
                    Agregar(editada);
                }
                else
                {
                    lineas[lineas.IndexOf(anterior)] = editada;
                    Refrescar();
                }
            }
            catch (ApiClienteException error)
            {
                ventana.Mensaje.Text = error.Message;
            }
            catch (OperationCanceledException)
            {
                ventana.Mensaje.Text = "Consulta cancelada.";
            }
            finally
            {
                cargandoEditor = false;
            }
        }
        ventana.Cuerpo.Children.Add(botones);
        ventana.Cuerpo.Children.Add(tabla);
        ventana.Cuerpo.Children.Add(total);
        Refrescar();

        void Agregar(FilaCompra item)
        {
            if (lineas.Any(fila => (fila.Datos.ProductoNuevo is null) != (item.Datos.ProductoNuevo is null)))
            {
                ventana.Mensaje.Text = "Registre las altas y las compras de consumibles existentes por separado.";
                return;
            }

            if (lineas.Count >= 100 || (item.Datos.ProductoNuevo is null &&
                lineas.Any(fila => fila.Datos.CodigoBarras == item.Datos.CodigoBarras)))
            {
                ventana.Mensaje.Text = "El consumible ya está incluido o se alcanzó el límite de líneas.";
                return;
            }

            lineas.Add(item);
            Refrescar();
        }

        void Refrescar()
        {
            tabla.ItemsSource = lineas.ToArray();
            total.Text = string.Create(CultureInfo.CurrentCulture, $"Total: {lineas.Sum(item => item.Monto):N2}");
        }

        ventana.AgregarAcciones("Registrar compra", async () =>
        {
            if (cargandoEditor)
            {
                ventana.Mensaje.Text = "Espere a que termine la edición de la línea.";
                return false;
            }

            if (proveedor is null || fecha.SelectedDate is not DateTime dia || lineas.Count == 0)
            {
                ventana.Mensaje.Text = "Seleccione proveedor y fecha e incluya al menos una línea.";
                return false;
            }

            bool altas = lineas.Any(item => item.Datos.ProductoNuevo is not null);
            string mensaje = altas ? "La compra de productos nuevos se registrará y aplicará de inmediato."
                : "La compra quedará pendiente de aprobación.";
            if (lineas.Any(item => item.Datos.ProductoNuevo?.Tallas is { Count: > 0 }))
            {
                mensaje += " El detalle de compra conservará el total. El alta por talla se registrará en auditoría.";
            }

            if (new ConfirmacionWindow(ventana, "Registrar adquisición", mensaje).ShowDialog() != true)
            {
                return false;
            }

            await cliente.RegistrarCompraAsync(new()
            {
                IdProveedor = proveedor.Id,
                Fecha = DateOnly.FromDateTime(dia),
                ConfirmarAltas = altas,
                Detalles = lineas.Select(item => item.Datos).ToArray()
            }, ct);
            return true;
        });
        return ventana;
    }

    internal static FilaCompra? EditarLinea(Window owner, DetalleProductoDto? existente, IReadOnlyList<CategoriaAreaDto> categorias,
        IReadOnlyList<MedidaDto> medidas, IReadOnlyList<TallaDto> tallas, FilaCompra? anterior)
    {
        var anteriorAlta = anterior?.Datos.ProductoNuevo;
        var ventana = new VentanaAdquisiciones(owner, existente?.Producto.Nombre ?? "Producto nuevo")
        {
            Width = existente is null ? 660 : 440,
            Height = existente is null ? 710 : 370
        };
        var entradaCantidad = Texto(12, (anterior?.Cantidad ?? 1).ToString(CultureInfo.CurrentCulture));
        var panelCantidad = new StackPanel();
        Campo(panelCantidad, "Cantidad comprada", entradaCantidad);
        ventana.Cuerpo.Children.Add(panelCantidad);
        var precio = Campo(ventana.Cuerpo, "Costo unitario", Texto(12, (anterior?.Precio ?? 0).ToString(CultureInfo.CurrentCulture)));
        ventana.VincularError("Cantidad", entradaCantidad);
        ventana.VincularError("PrecioUnitario", precio);

        bool reposicionPorTallas = existente is { Tallas.Count: > 0 };
        if (existente is not null && (reposicionPorTallas ? existente.Medidas.Count != 0 : existente.Medidas.Count != 1))
        {
            ventana.Cuerpo.Children.Add(new TextBlock
            {
                Text = "Este consumible requiere conciliar su control de existencias antes de reponerlo.",
                TextWrapping = TextWrapping.Wrap
            });
            ventana.AgregarAcciones("Cerrar");
            ventana.ShowDialog();
            return null;
        }

        var categoria = Opciones(categorias.Select(item => new Opcion(item.Id, $"{item.NombreArea} · {item.CodigoPrefijo}")), "Nombre", "Id");
        categoria.SelectedValue = anteriorAlta?.IdCategoria;
        var tipo = new ComboBox { ItemsSource = Tipos, SelectedItem = anteriorAlta?.Tipo ?? Tipos[0] };
        var nombre = Texto(300, anteriorAlta?.Nombre);
        var marca = Texto(50, anteriorAlta?.Marca);
        var modelo = Texto(50, anteriorAlta?.Modelo);
        var serie = Texto(50, anteriorAlta?.Serie);
        var minimo = Texto(12, (anteriorAlta?.StockMinimo ?? 0).ToString(CultureInfo.CurrentCulture));
        var entrega = Texto(10, anteriorAlta?.LeadTimeDias?.ToString(CultureInfo.CurrentCulture));
        var alternativo = Texto(50, anteriorAlta?.CodigoProveedor);
        var medida = Opciones(medidas, "Nombre", "Id");
        medida.SelectedValue = anteriorAlta?.IdMedida;
        var panelMedida = new StackPanel();
        Campo(panelMedida, "Unidad de medida", medida);
        var editor = new EditorTallasCompra(tallas, anteriorAlta?.Tallas ?? [], ventana);
        var modo = new ComboBox();
        modo.Items.Add(new ComboBoxItem { Content = "Unidad de medida" });
        modo.Items.Add(new ComboBoxItem { Content = "Tallas" });
        modo.SelectedIndex = anteriorAlta?.Tallas is { Count: > 0 } ? 1 : 0;
        var totalTallas = new TextBlock();
        if (existente is null)
        {
            var informacion = new TextBlock { Text = "El código interno se asignará al confirmar la adquisición." };
            informacion.SetResourceReference(FrameworkElement.StyleProperty, "TextoAuxiliar");
            ventana.Cuerpo.Children.Add(informacion);
            Campo(ventana.Cuerpo, "Categoría y área", categoria);
            Campo(ventana.Cuerpo, "Tipo", tipo);
            Campo(ventana.Cuerpo, "Nombre", nombre);
            Campo(ventana.Cuerpo, "Marca", marca);
            Campo(ventana.Cuerpo, "Modelo", modelo);
            Campo(ventana.Cuerpo, "Serie", serie);
            Campo(ventana.Cuerpo, "Stock mínimo", minimo);
            Campo(ventana.Cuerpo, "Días de entrega", entrega);
            Campo(ventana.Cuerpo, "Código comercial", alternativo);
            Campo(ventana.Cuerpo, "Control de existencias", modo);
            ventana.Cuerpo.Children.Add(panelMedida);
            ventana.Cuerpo.Children.Add(editor);
            ventana.Cuerpo.Children.Add(totalTallas);
            ventana.VincularError("IdCategoria", categoria);
            ventana.VincularError("Nombre", nombre);
            ventana.VincularError("StockMinimo", minimo);
            ventana.VincularError("IdMedida", medida);
            ventana.VincularError("CodigoProveedor", alternativo);

            int seleccionado = modo.SelectedIndex;
            bool revirtiendo = false;
            modo.SelectionChanged += (_, _) =>
            {
                if (revirtiendo || modo.SelectedIndex == seleccionado)
                {
                    return;
                }

                bool descarta = seleccionado == 1 ? editor.TieneDatos
                    : medida.SelectedValue is not null || entradaCantidad.Text.Trim() != "1";
                if (descarta && new ConfirmacionWindow(ventana, "Cambiar control",
                    "Se descartarán los datos de la modalidad anterior.").ShowDialog() != true)
                {
                    revirtiendo = true;
                    modo.SelectedIndex = seleccionado;
                    revirtiendo = false;
                    return;
                }

                if (seleccionado == 1)
                {
                    editor.Limpiar();
                }
                else
                {
                    medida.SelectedIndex = -1;
                    entradaCantidad.Text = "1";
                }

                seleccionado = modo.SelectedIndex;
                MostrarModalidad();
            };
            editor.Cambio += (_, _) => MostrarModalidad();
            MostrarModalidad();
        }
        else
        {
            string control = reposicionPorTallas
                ? "Control por tallas. La distribución se indicará al aprobar."
                : "Unidad de medida: " + existente.Medidas[0].Nombre;
            ventana.Cuerpo.Children.Insert(1, new TextBlock { Text = control, TextWrapping = TextWrapping.Wrap });
        }

        void MostrarModalidad()
        {
            bool porTallas = modo.SelectedIndex == 1;
            panelCantidad.Visibility = panelMedida.Visibility = porTallas ? Visibility.Collapsed : Visibility.Visible;
            editor.Visibility = totalTallas.Visibility = porTallas ? Visibility.Visible : Visibility.Collapsed;
            totalTallas.Text = string.Create(CultureInfo.CurrentCulture, $"Cantidad total: {editor.Total}");
        }

        FilaCompra? fila = null;
        ventana.AgregarAcciones(anterior is null ? "Añadir línea" : "Actualizar línea", () =>
        {
            bool porTallas = existente is null && modo.SelectedIndex == 1;
            decimal cantidad;
            if (porTallas)
            {
                cantidad = editor.Total;
                if (cantidad <= 0 || cantidad > 99999999.99m)
                {
                    return Task.FromResult(ventana.MostrarError("Tallas", "Agregue tallas con un total de unidades válido."));
                }
            }
            else if (!Decimal(entradaCantidad.Text, out cantidad) || cantidad <= 0)
            {
                return Task.FromResult(ventana.MostrarError("Cantidad", "Ingrese una cantidad positiva con hasta dos decimales."));
            }

            if (!Decimal(precio.Text, out decimal costo))
            {
                return Task.FromResult(ventana.MostrarError("PrecioUnitario", "Ingrese un costo no negativo con hasta dos decimales."));
            }

            NuevoProductoCompraRequest? alta = null;
            if (existente is null)
            {
                if (categoria.SelectedValue is not int id || tipo.SelectedItem is not string clase)
                {
                    return Task.FromResult(ventana.MostrarError("IdCategoria", "Seleccione la categoría y el tipo de producto."));
                }

                if (string.IsNullOrWhiteSpace(nombre.Text))
                {
                    return Task.FromResult(ventana.MostrarError("Nombre", "Ingrese el nombre del producto."));
                }

                if (clase == "Activo" && cantidad != 1m)
                {
                    return Task.FromResult(ventana.MostrarError(porTallas ? "Tallas" : "Cantidad", "Cada activo nuevo requiere una unidad."));
                }

                if (!Decimal(minimo.Text, out decimal stock) || !EnteroOpcional(entrega.Text, out int? dias))
                {
                    return Task.FromResult(ventana.MostrarError("StockMinimo", "Revise el stock mínimo y el plazo de entrega."));
                }

                int? idMedida = !porTallas && medida.SelectedValue is int m ? m : null;
                if (!porTallas && clase == "Consumible" && idMedida is null)
                {
                    return Task.FromResult(ventana.MostrarError("IdMedida", "Seleccione la unidad de medida del consumible."));
                }

                alta = new(id, nombre.Text, clase, marca.Text, modelo.Text, serie.Text, stock, dias,
                    alternativo.Text, idMedida, porTallas ? editor.ObtenerTallas() : []);
            }

            string? nombreMedida = existente is null ? (medida.SelectedItem as MedidaDto)?.Nombre : reposicionPorTallas ? null : existente.Medidas[0].Nombre;
            if (!porTallas && string.Equals(nombreMedida, "Unidad", StringComparison.OrdinalIgnoreCase)
                && decimal.Truncate(cantidad) != cantidad)
            {
                return Task.FromResult(ventana.MostrarError("Cantidad", "La medida Unidad requiere cantidades enteras."));
            }

            if (reposicionPorTallas && decimal.Truncate(cantidad) != cantidad)
            {
                return Task.FromResult(ventana.MostrarError("Cantidad", "Ingrese un total entero. Las tallas se distribuirán al aprobar."));
            }

            fila = new(existente?.Producto.Nombre ?? nombre.Text, existente?.Producto.Tipo ?? alta!.Tipo, new DetalleCompraRequest
            {
                CodigoBarras = existente?.Producto.CodigoBarras ?? "",
                Cantidad = cantidad,
                PrecioUnitario = costo,
                ProductoNuevo = alta
            });
            return Task.FromResult(true);
        });
        return ventana.ShowDialog() == true ? fila : null;
    }

    private sealed record Opcion(int Id, string Nombre);
    internal sealed record FilaCompra(string Nombre, string Tipo, DetalleCompraRequest Datos)
    {
        public string Origen => Datos.ProductoNuevo is null ? "Existente" : "Nuevo";
        public decimal Cantidad => Datos.Cantidad;
        public decimal Precio => Datos.PrecioUnitario;
        public decimal Monto => decimal.Round(Cantidad * Precio, 2, MidpointRounding.AwayFromZero);
    }
}
