using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Productos;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal sealed class EditorTallasCompra : StackPanel
{
    private readonly List<FilaTalla> _filas = [];
    private readonly DataGrid _tabla;

    private readonly ComboBox _tallaCapturada;
    private readonly TextBox _cantidadCapturada;

    internal bool TieneDatos => _filas.Count > 0 || _tallaCapturada.SelectedIndex >= 0 || _cantidadCapturada.Text.Length > 0;
    internal event EventHandler? Cambio;
    internal long Total => _filas.Sum(item => (long)item.Cantidad);
    internal IReadOnlyList<CantidadPorTallaRequest> ObtenerTallas()
        => _filas.Select(item => new CantidadPorTallaRequest(item.Id, item.Cantidad)).ToArray();

    internal EditorTallasCompra(IReadOnlyList<TallaDto> catalogo, IReadOnlyList<CantidadPorTallaRequest> inicial,
        VentanaAdquisiciones ventana, IReadOnlyList<TallaAsignadaDto>? saldos = null, bool descuento = false)
    {
        var vigentes = saldos?.ToDictionary(item => item.Id, item => item.Cantidad) ?? [];
        _tabla = saldos is null ? Tabla(("Talla", "Nombre"), ("Cantidad", "Cantidad"))
           : Tabla(("Talla", "Nombre"), ("Existencias", "Anterior"), (descuento ? "Salida" : "Ingreso", "Cantidad"), ("Resultado estimado", "Posterior"));
        foreach (var item in inicial)
        {
            var talla = catalogo.FirstOrDefault(opcion => opcion.Id == item.IdTalla);
            _filas.Add(new(item.IdTalla, talla?.Nombre ?? item.IdTalla.ToString(CultureInfo.CurrentCulture), item.Cantidad, vigentes.GetValueOrDefault(item.IdTalla), descuento));
        }

        var controles = new WrapPanel();
        _tallaCapturada = Campo(controles, "Talla", Opciones(catalogo, "Nombre", "Id"));
        _tallaCapturada.MinWidth = 115;
        _cantidadCapturada = Campo(controles, "Unidades", Texto(10));
        _cantidadCapturada.Width = 90;
        controles.Children.Add(Boton("Añadir talla", (_, _) =>
        {
            if (_tallaCapturada.SelectedItem is not TallaDto talla)
            {
                ventana.MostrarError("Tallas", "Seleccione una talla del catálogo.");
                return;
            }

            if (!EnteroOpcional(_cantidadCapturada.Text, out int? unidades) || unidades is not > 0)
            {
                ventana.MostrarError("Tallas", "Ingrese una cantidad entera mayor que cero.");
                return;
            }

            if (_filas.Any(item => item.Id == talla.Id))
            {
                ventana.MostrarError("Tallas", "La talla ya está incluida. Quítela para ingresar otra cantidad.");
                return;
            }

            int anterior = vigentes.GetValueOrDefault(talla.Id);
            if (descuento && unidades.Value > anterior)
            {
                ventana.MostrarError("Tallas", "La cantidad supera las existencias de esta talla.");
                return;
            }

            _filas.Add(new(talla.Id, talla.Nombre, unidades.Value, anterior, descuento));
            _cantidadCapturada.Clear();
            Actualizar();
        }));
        controles.Children.Add(Boton("Quitar talla", (_, _) =>
        {
            if (_tabla.SelectedItem is FilaTalla fila)
            {
                _filas.Remove(fila);
                Actualizar();
            }
        }));
        _tabla.MinHeight = 90;
        _tabla.MaxHeight = 190;
        Children.Add(controles);
        Children.Add(_tabla);
        ventana.VincularError("Tallas", _tallaCapturada);
        Actualizar();
    }

    internal void Limpiar()
    {
        _tallaCapturada.SelectedIndex = -1;
        _cantidadCapturada.Clear();
        _filas.Clear();
        Actualizar();
    }

    private void Actualizar()
    {
        _tabla.ItemsSource = _filas.ToArray();
        Cambio?.Invoke(this, EventArgs.Empty);
    }

    private sealed record FilaTalla(int Id, string Nombre, int Cantidad, int Anterior, bool Descuento)
    {
        public long Posterior => (long)Anterior + (Descuento ? -Cantidad : Cantidad);
    }
}
