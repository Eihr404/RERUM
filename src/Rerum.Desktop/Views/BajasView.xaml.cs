using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Bajas;
using Rerum.Contracts.Productos;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Views;

public sealed partial class BajasView : UserControl
{
    private CancellationTokenSource? _vigencia;

    public BajasView() => InitializeComponent();

    private async void AlCargar(object sender, RoutedEventArgs e)
    {
        _vigencia ??= new();
        Alta.IsEnabled = DataContext is ContextoModulo { Sesion.UsuarioActual.SoloLectura: false };
        await EjecutarAsync(ListarAsync);
    }

    private void AlDescargar(object sender, RoutedEventArgs e)
    {
        _vigencia?.Cancel();
        _vigencia?.Dispose();
        _vigencia = null;
    }

    private async void Actualizar(object sender, RoutedEventArgs e) => await EjecutarAsync(ListarAsync);

    private async void Detalle(object sender, RoutedEventArgs e)
    {
        if (Tabla.SelectedItem is FilaBaja fila && Window.GetWindow(this) is { } owner)
        {
            await EjecutarAsync(async (contexto, ct) =>
            {
                if (await MostrarDetalleAsync(owner, contexto, fila.Registro.Id, ct))
                {
                    await ListarAsync(contexto, ct);
                }
            });
        }
    }

    private async void Registrar(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is { } owner)
        {
            await EjecutarAsync(async (contexto, ct) =>
            {
                if (RegistrarBaja(owner, contexto, ct))
                {
                    await ListarAsync(contexto, ct);
                }
            });
        }
    }

    private async Task ListarAsync(ContextoModulo contexto, CancellationToken ct)
    {
        if (Desde.SelectedDate > Hasta.SelectedDate)
        {
            Estado.Text = "La fecha inicial debe ser anterior o igual a la fecha final.";
            return;
        }

        var filtros = new List<string> { $"texto={Uri.EscapeDataString(Texto.Text.Trim())}" };
        AgregarFiltro("tipo", (Tipo.SelectedItem as ComboBoxItem)?.Tag as string);
        AgregarFiltro("estadoAprobacion", (FiltroEstado.SelectedItem as ComboBoxItem)?.Tag as string);
        AgregarFiltro("desde", Desde.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AgregarFiltro("hasta", Hasta.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        var registros = await EnviarAsync<BajaDto[]>(contexto, HttpMethod.Get,
            $"/bajas?{string.Join('&', filtros)}", null, ct) ?? [];
        Tabla.ItemsSource = registros.Select(baja => new FilaBaja(baja)).ToArray();
        Estado.Text = registros.Length == 0 ? "No se encontraron bajas." : $"{registros.Length} registros.";

        void AgregarFiltro(string nombre, string? valor)
        {
            if (!string.IsNullOrEmpty(valor))
            {
                filtros.Add($"{nombre}={Uri.EscapeDataString(valor)}");
            }
        }
    }

    private static bool RegistrarBaja(Window owner, ContextoModulo contexto, CancellationToken ct)
    {
        var ventana = new VentanaAdquisiciones(owner, "Deshabilitar o eliminar producto");
        using var selector = new SelectorProductos { DataContext = contexto, MaxHeight = 300, ExigirCodigoInequivoco = true };
        ventana.Cuerpo.Children.Add(selector);
        var tipo = new ComboBox { ItemsSource = new[] { Etiqueta("LOGICA"), Etiqueta("FISICA") }, SelectedIndex = 0 };
        var motivo = new TextBox { MaxLength = 100 };
        var justificacion = new TextBox { MaxLength = 2000, TextWrapping = TextWrapping.Wrap };
        AgregarCampo(ventana, "Acción", tipo);
        var explicacion = new TextBlock { Text = ExplicarAccion(false), TextWrapping = TextWrapping.Wrap };
        tipo.SelectionChanged += (_, _) => explicacion.Text = ExplicarAccion(tipo.SelectedIndex == 1);
        ventana.Cuerpo.Children.Add(explicacion);
        AgregarCampo(ventana, "Motivo", motivo);
        AgregarCampo(ventana, "Justificación", justificacion);
        ventana.VincularError("Motivo", motivo);
        ventana.VincularError("Justificacion", justificacion);

        ventana.AgregarAcciones("Revisar y confirmar", async () =>
        {
            if (selector.Seleccion is not { } producto || producto.Estado == "BAJA")
            {
                return ventana.MostrarError("CodigoBarras", "Seleccione un producto que no esté dado de baja.");
            }

            var detalle = await EnviarAsync<DetalleProductoDto>(contexto, HttpMethod.Get,
                $"/api/productos/detalle?codigo={Uri.EscapeDataString(producto.CodigoBarras)}", null, ct);
            if (detalle is null)
            {
                return ventana.MostrarError("CodigoBarras", "No se pudieron comprobar los datos del producto.");
            }

            bool fisica = tipo.SelectedIndex == 1;
            var vigente = detalle.Producto;
            string modalidad = detalle.Tallas.Count > 0 ? "Por talla"
                : detalle.Medidas.Count > 0 ? detalle.Medidas[0].Nombre
                : vigente.EsActivo ? "Activo individual" : "Sin modalidad registrada";
            string resumen = $"{vigente.CodigoBarras} · {vigente.Nombre}\n{vigente.CategoriaArea} · {Etiqueta(vigente.EstadoOperativo)}\n"
                + $"{Etiqueta(vigente.Estado)} · Existencias: {vigente.CantidadActual} · {modalidad}\n\n{ExplicarAccion(fisica)}";
            string accion = Etiqueta(fisica ? "FISICA" : "LOGICA");
            if (new ConfirmacionWindow(ventana, accion, resumen, accion, destructiva: fisica).ShowDialog() != true)
            {
                return false;
            }

            await EnviarAsync<BajaDto>(contexto, HttpMethod.Post, "/bajas", new CrearBajaRequest
            {
                CodigoBarras = producto.CodigoBarras,
                Tipo = fisica ? "FISICA" : "LOGICA",
                Motivo = motivo.Text.Trim(),
                Justificacion = justificacion.Text.Trim()
            }, ct);
            return true;
        });

        return ventana.ShowDialog() == true;
    }

    internal static async Task<bool> MostrarDetalleAsync(Window owner, ContextoModulo contexto, int id, CancellationToken ct)
    {
        string ruta = string.Create(CultureInfo.InvariantCulture, $"/bajas/{id}");
        if (await EnviarAsync<BajaDto>(contexto, HttpMethod.Get, ruta, null, ct) is not { } detalle)
        {
            return false;
        }

        var ventana = new VentanaAdquisiciones(owner, "Detalle de baja");
        ventana.Cuerpo.Children.Add(new TextBlock
        {
            Text = $"{detalle.CodigoBarrasSnapshot} · {detalle.NombreProductoSnapshot}\n"
                + $"{Etiqueta(detalle.Tipo)} · {Etiqueta(detalle.EstadoAprobacion)} · {FechaLocal(detalle.FechaBaja)}\n"
                + $"Registró: {detalle.Admin}\nAutorizó: {detalle.Autoriza ?? "—"}\n"
                + $"Motivo: {detalle.Motivo ?? "—"}\nJustificación: {detalle.Justificacion ?? "—"}\n"
                + $"Motivo de rechazo: {detalle.MotivoRechazo ?? "—"}",
            TextWrapping = TextWrapping.Wrap
        });

        if (detalle.EstadoAprobacion == "PENDIENTE"
            && contexto.Sesion.UsuarioActual is { Rol: "r_admin", SoloLectura: false })
        {
            return MostrarDecision(ventana, contexto, ruta, ct);
        }

        ventana.AgregarAcciones("Cerrar");
        ventana.ShowDialog();
        return false;
    }

    internal static bool MostrarDecision(VentanaAdquisiciones ventana, ContextoModulo contexto, string ruta, CancellationToken ct)
    {
        var decision = new ComboBox { ItemsSource = new[] { "Aprobar", "Rechazar" }, SelectedIndex = 0 };
        var motivo = new TextBox { MaxLength = 300 };
        AgregarCampo(ventana, "Decisión", decision);
        AgregarCampo(ventana, "Motivo del rechazo", motivo);
        ventana.AgregarAcciones("Confirmar decisión", async () =>
        {
            bool aprobar = decision.SelectedIndex == 0;
            if (!aprobar && string.IsNullOrWhiteSpace(motivo.Text))
            {
                return ventana.MostrarError("motivo", "Indique el motivo del rechazo.");
            }

            string accion = aprobar ? "aprobar" : "rechazar";
            if (new ConfirmacionWindow(ventana, "Resolver solicitud", $"¿Confirma que desea {accion} la solicitud?").ShowDialog() != true)
            {
                return false;
            }

            await EnviarAsync<object>(contexto, HttpMethod.Post, $"{ruta}/{accion}",
                aprobar ? null : new MotivoRechazoRequest { Motivo = motivo.Text.Trim() }, ct);
            return true;
        });
        return ventana.ShowDialog() == true;
    }

    private static void AgregarCampo(VentanaAdquisiciones ventana, string texto, Control control)
    {
        ventana.Cuerpo.Children.Add(new Label { Content = texto, Target = control });
        ventana.Cuerpo.Children.Add(control);
    }

    internal static Task<T?> EnviarAsync<T>(ContextoModulo contexto, HttpMethod metodo, string ruta, object? contenido, CancellationToken ct)
    {
        if (contexto.Sesion is not { UrlServidor: { } origen, Token: { } token })
        {
            throw new OperationCanceledException("La sesión terminó.");
        }

        return contexto.Cliente.EnviarAsync<T>(metodo, origen, ruta, token, contenido, ct);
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
            if (Estado.Text == "Consultando…")
            {
                Estado.Text = string.Empty;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ApiClienteException error)
        {
            Estado.Text = error.Message;
        }
        finally
        {
            IsEnabled = true;
        }
    }

    internal static string FechaLocal(DateTimeOffset fecha)
        => TimeZoneInfo.ConvertTime(fecha, ZonaHorariaCliente.Local).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    internal static string Etiqueta(string codigo) => codigo switch
    {
        "LOGICA" => "Deshabilitar",
        "FISICA" => "Eliminar definitivamente",
        _ => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(codigo.ToLowerInvariant().Replace('_', ' '))
    };

    private static string ExplicarAccion(bool fisica) => fisica
        ? "El producto se eliminará del inventario únicamente si cumple las condiciones establecidas. Esta acción no puede deshacerse desde la aplicación."
        : "El producto dejará de estar disponible para nuevas operaciones y conservará su registro e historial.";

    private sealed record FilaBaja(BajaDto Registro)
    {
        public string Fecha => FechaLocal(Registro.FechaBaja);
        public string Tipo => Etiqueta(Registro.Tipo);
        public string Estado => Etiqueta(Registro.EstadoAprobacion);
    }
}
