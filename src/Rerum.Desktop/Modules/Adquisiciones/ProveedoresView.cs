using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Services.Conexion;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal sealed class ProveedoresView : UserControl, IDisposable
{
    private CancellationTokenSource? _vigencia;
    public ProveedoresView()
    {
        Loaded += Cargar;
        Unloaded += (_, _) => Dispose();
    }

    private void Cargar(object sender, RoutedEventArgs e)
    {
        if (_vigencia is not null || DataContext is not ContextoModulo contexto)
        {
            return;
        }

        _vigencia = new();
        var ct = _vigencia.Token;
        var cliente = new ClienteAdquisiciones(contexto);
        var selector = new SelectorProveedores(cliente, ct);
        var panel = new StackPanel();
        var botones = new WrapPanel();
        bool escritura = contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false };
        if (escritura)
        {
            botones.Children.Add(Boton("Nuevo proveedor", async (_, _) => await EditarAsync(null)));
            botones.Children.Add(Boton("Editar", async (_, _) =>
            {
                if (selector.Seleccion is { } dato)
                {
                    await EditarAsync(dato);
                }
            }));
            botones.Children.Add(Boton("Nueva área comercial", async (_, _) =>
            {
                if (ct.IsCancellationRequested || Window.GetWindow(this) is not { } owner)
                {
                    return;
                }

                var ventana = new VentanaAdquisiciones(owner, "Área comercial");
                var nombre = Campo(ventana.Cuerpo, "Nombre", Texto(60));
                ventana.AgregarAcciones("Crear área", async () =>
                {
                    await cliente.GuardarAreaAsync(new() { Nombre = nombre.Text }, ct);
                    return true;
                });
                if (ventana.ShowDialog() == true)
                {
                    await selector.ActualizarAsync(cargarAreas: true);
                }
            }));
        }

        botones.Children.Add(Boton("Historial de compras", (_, _) =>
        {
            if (selector.Seleccion is { } dato && !ct.IsCancellationRequested && Window.GetWindow(this) is { } owner)
            {
                var ventana = new VentanaAdquisiciones(owner, "Compras de " + dato.Nombre);
                var historial = new ComprasView(dato.Id) { DataContext = contexto };
                ventana.Cuerpo.Children.Add(historial);
                ventana.AgregarAcciones("Cerrar");
                ventana.ShowDialog();
            }
        }));
        panel.Children.Add(botones);
        panel.Children.Add(selector);
        Content = panel;

        async Task EditarAsync(ProveedorDto? dato)
        {
            if (ct.IsCancellationRequested || Window.GetWindow(this) is not { } owner)
            {
                return;
            }

            var ventana = EditorProveedor(owner, selector.Areas, dato, cliente, ct);
            if (ventana.ShowDialog() == true)
            {
                await selector.ActualizarAsync();
            }
        }
    }

    internal static VentanaAdquisiciones EditorProveedor(Window owner, IReadOnlyList<AreaProveedorDto> areas,
        ProveedorDto? dato, ClienteAdquisiciones cliente, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, dato is null ? "Nuevo proveedor" : "Editar proveedor");
        var area = Campo(ventana.Cuerpo, "Área comercial", Opciones(areas, "Nombre", "Id"));
        area.SelectedValue = dato?.IdAreaProveedor;
        var codigo = Campo(ventana.Cuerpo, "Código", Texto(13, dato?.Codigo));
        codigo.IsReadOnly = dato is not null;
        var nombre = Campo(ventana.Cuerpo, "Nombre", Texto(100, dato?.Nombre));
        var telefono = Campo(ventana.Cuerpo, "Teléfono", Texto(20, dato?.Telefono));
        var correo = Campo(ventana.Cuerpo, "Correo de contacto", Texto(100, dato?.CorreoContacto));
        var descripcion = Campo(ventana.Cuerpo, "Descripción comercial", Texto(0, dato?.Descripcion));
        var entrega = Campo(ventana.Cuerpo, "Días de entrega", Texto(10, dato?.LeadTimeDias?.ToString(System.Globalization.CultureInfo.CurrentCulture)));
        ventana.VincularError("IdAreaProveedor", area);
        ventana.VincularError("Codigo", codigo);
        ventana.VincularError("Nombre", nombre);
        ventana.VincularError("Telefono", telefono);
        ventana.VincularError("CorreoContacto", correo);
        ventana.VincularError("LeadTimeDias", entrega);
        ventana.AgregarAcciones("Guardar", async () =>
        {
            if (area.SelectedValue is not int id)
            {
                return ventana.MostrarError("IdAreaProveedor", "Seleccione un área comercial.");
            }

            if (string.IsNullOrWhiteSpace(codigo.Text))
            {
                return ventana.MostrarError("Codigo", "Ingrese el código del proveedor.");
            }

            if (string.IsNullOrWhiteSpace(nombre.Text))
            {
                return ventana.MostrarError("Nombre", "Ingrese el nombre del proveedor.");
            }

            if (string.IsNullOrWhiteSpace(telefono.Text))
            {
                return ventana.MostrarError("Telefono", "Ingrese el teléfono del proveedor.");
            }

            if (!EnteroOpcional(entrega.Text, out int? dias))
            {
                return ventana.MostrarError("LeadTimeDias", "Ingrese un plazo de entrega no negativo.");
            }

            await cliente.GuardarProveedorAsync(dato?.Id, new GuardarProveedorRequest
            {
                IdAreaProveedor = id,
                Codigo = codigo.Text,
                Nombre = nombre.Text,
                Telefono = telefono.Text,
                CorreoContacto = correo.Text,
                Descripcion = descripcion.Text,
                LeadTimeDias = dias
            }, ct);
            return true;
        });
        return ventana;
    }

    public void Dispose()
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
        GC.SuppressFinalize(this);
    }
}
