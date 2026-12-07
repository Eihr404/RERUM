using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Rerum.Desktop.Services;

namespace Rerum.Desktop.ViewModels;

internal sealed record RutaVisual(string Grupo, string Titulo, string Icono);

internal sealed class ShellViewModel : INotifyPropertyChanged
{
    private bool _expandido = true;
    private bool _oscuro;
    private RutaVisual? _ruta;
    private string _busqueda = string.Empty;

    public ShellViewModel(ConexionViewModel conexion, Action abrirConfiguracionConexion)
    {
        Conexion = conexion;
        AbrirConfiguracionConexion = new ComandoVisual(abrirConfiguracionConexion);
        _ruta = Rutas[0];
        AlternarMenu = new ComandoVisual(() => Expandido = !Expandido);
        IrConfiguracion = new ComandoVisual(() => Ruta = Rutas[^1]);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<RutaVisual> Rutas { get; } =
    [
        new("Inicio", "Inicio", ""),
        new("Inventario", "Productos", ""),
        new("Inventario", "Categorías y áreas", ""),
        new("Inventario", "Alertas de stock", ""),
        new("Operaciones", "Compras", ""),
        new("Operaciones", "Movimientos", ""),
        new("Operaciones", "Préstamos", ""),
        new("Operaciones", "Devoluciones", ""),
        new("Operaciones", "Bajas", ""),
        new("Directorio", "Trabajadores", ""),
        new("Directorio", "Proveedores", ""),
        new("Administración", "Usuarios", ""),
        new("Administración", "Aprobaciones", ""),
        new("Administración", "Reportes", ""),
        new("Administración", "Historial y auditoría", ""),
        new("Administración", "Importación", ""),
        new("Administración", "Respaldos", ""),
        new("Configuración", "Configuración", "")
    ];

    public ConexionViewModel Conexion { get; }

    public ICommand AbrirConfiguracionConexion { get; }
    public ICommand AlternarMenu { get; }
    public ICommand IrConfiguracion { get; }

    public bool Expandido
    {
        get => _expandido;
        private set => Cambiar(ref _expandido, value);
    }

    public bool Oscuro
    {
        get => _oscuro;
        set
        {
            if (Cambiar(ref _oscuro, value))
            {
                TemaVisual.Aplicar(value);
            }
        }
    }

    public RutaVisual? Ruta
    {
        get => _ruta;
        set
        {
            if (value is not null && Cambiar(ref _ruta, value))
            {
                Notificar(nameof(EnInicio));
                Notificar(nameof(EnConfiguracion));
            }
        }
    }

    public bool EnInicio => Ruta == Rutas[0];

    public bool EnConfiguracion => Ruta == Rutas[^1];

    public string Busqueda
    {
        get => _busqueda;
        set => Cambiar(ref _busqueda, value);
    }

    private bool Cambiar<T>(ref T campo, T valor, [CallerMemberName] string? propiedad = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor))
        {
            return false;
        }

        campo = valor;
        Notificar(propiedad);
        return true;
    }

    private void Notificar(string? propiedad) => PropertyChanged?.Invoke(
        this, new PropertyChangedEventArgs(propiedad));
}
