using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Prestamos.Views;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.ViewModels;

internal sealed record RutaVisual(string Grupo, string Titulo, string Icono, bool SoloAdministrador = false);

internal sealed class ShellViewModel : INotifyPropertyChanged
{
    private bool _expandido = true;
    private bool _oscuro = TemaVisual.EsOscuro;
    private RutaVisual? _ruta;
    private string _busqueda = string.Empty;
    private string? _filtroPrestamoInicial;

    public ShellViewModel(ConexionViewModel conexion, Action abrirConfiguracionConexion, MainWindowViewModel? sesion = null,
        AuditoriaViewModel? auditoria = null, ContextoModulo? modulos = null)
    {
        Conexion = conexion;
        Sesion = sesion;
        Auditoria = auditoria;
        Modulos = modulos;
        Dashboard = modulos is null ? null : new DashboardViewModel(modulos, NavegarA);
        AbrirConfiguracionConexion = new ComandoVisual(abrirConfiguracionConexion);
        _ruta = Inicio;
        if (sesion is not null)
        {
            sesion.PropertyChanged += (_, cambio) =>
            {
                if (cambio.PropertyName == nameof(MainWindowViewModel.EsAdministrador))
                {
                    if (Ruta is { SoloAdministrador: true } && !sesion.EsAdministrador)
                    {
                        Ruta = Inicio;
                    }

                    Notificar(nameof(Rutas));
                    NotificarAuditoria();
                    NotificarModulos();
                }
            };
        }
        AlternarMenu = new ComandoVisual(() => Expandido = !Expandido);
        IrConfiguracion = new ComandoVisual(() => Ruta = RutasDisponibles[^1]);
        IrAlertas = new ComandoVisual(() => NavegarA("Alertas de stock"));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<RutaVisual> Rutas => Sesion is null || Sesion.EsAdministrador
        ? RutasDisponibles
        : RutasDisponibles.Where(ruta => !ruta.SoloAdministrador).ToArray();

    private static RutaVisual Inicio => RutasDisponibles[0];
    private static readonly RutaVisual RutaAuditoria = new("Administración", "Historial y auditoría", "", SoloAdministrador: true);

    private static readonly RutaVisual[] RutasDisponibles =
    [
        new("Inicio", "Inicio", ""),
        new("Inventario", "Productos", ""),
        new("Inventario", "Categorías y áreas", "", SoloAdministrador: true),
        new("Inventario", "Alertas de stock", ""),
        new("Operaciones", "Compras", "", SoloAdministrador: true),
        new("Operaciones", "Movimientos", ""),
        new("Operaciones", "Préstamos", ""),
        new("Operaciones", "Devoluciones", ""),
        new("Operaciones", "Bajas", "", SoloAdministrador: true),
        new("Directorio", "Trabajadores", ""),
        new("Directorio", "Proveedores", "", SoloAdministrador: true),
        new("Administración", "Usuarios", "", SoloAdministrador: true),
        new("Administración", "Aprobaciones", "", SoloAdministrador: true),
        new("Administración", "Reportes", "", SoloAdministrador: true),
        RutaAuditoria,
        new("Administración", "Importación", "", SoloAdministrador: true),
        new("Administración", "Respaldos", "", SoloAdministrador: true),
        new("Configuración", "Configuración", "")
    ];

    public ConexionViewModel Conexion { get; }

    public MainWindowViewModel? Sesion { get; }
    private AuditoriaViewModel? Auditoria { get; }
    public AuditoriaViewModel? ContenidoAuditoria => EnAuditoria ? Auditoria : null;
    private ContextoModulo? Modulos { get; }
    public DashboardViewModel? Dashboard { get; }
    public bool EnCatalogos => Ruta?.Titulo == "Categorías y áreas" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin" };
    public ContextoModulo? ContenidoCatalogos => EnCatalogos ? Modulos : null;

    public bool EnProductos => Ruta?.Titulo == "Productos" && Modulos?.Sesion.EstaAutenticado == true;
    public ContextoModulo? ContenidoProductos => EnProductos ? Modulos : null;

    public bool EnProveedores => Ruta?.Titulo == "Proveedores" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin" };
    public bool EnMovimientos => Ruta?.Titulo == "Movimientos" && Modulos?.Sesion.EstaAutenticado == true;

    public ContextoModulo? ContenidoMovimientos => EnMovimientos ? Modulos : null;

    public bool EnCompras => Ruta?.Titulo == "Compras" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin" };
    public ContextoModulo? ContenidoProveedores => EnProveedores ? Modulos : null;
    public ContextoModulo? ContenidoCompras => EnCompras ? Modulos : null;

    public ContextoModulo? ContenidoTrabajadores => EnTrabajadores ? Modulos : null;
    public ContextoModulo? ContenidoUsuarios => EnUsuarios ? Modulos : null;
    public ConsultaModulo? ContenidoConsulta => Modulos is { Sesion.EstaAutenticado: true } contexto
        && RutaConsulta is { } ruta ? new(contexto, ruta) : null;
    public PrestamosModulo? ContenidoPrestamos => Modulos is { Sesion.EstaAutenticado: true } contexto
        && Ruta?.Titulo == "Préstamos" ? new(contexto, "Préstamos", FiltroPrestamoInicial) : null;

    public PrestamosModulo? ContenidoDevoluciones => Modulos is { Sesion.EstaAutenticado: true } contexto
        && Ruta?.Titulo == "Devoluciones" ? new(contexto, "Devoluciones") : null;
    public bool EnConsulta => Modulos?.Sesion.EstaAutenticado == true && RutaConsulta is not null;
    public bool EnImportacion => Ruta?.Titulo == "Importación" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin", Sesion.UsuarioActual.SoloLectura: false };
    public ContextoModulo? ContenidoImportacion => EnImportacion ? Modulos : null;
    public bool EnBajas => Ruta?.Titulo == "Bajas" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin" };
    public ContextoModulo? ContenidoBajas => EnBajas ? Modulos : null;
    public bool EnAlertasStock => Ruta?.Titulo == "Alertas de stock" && Modulos?.Sesion.EstaAutenticado == true;
    public bool EnReportes => Ruta?.Titulo == "Reportes" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin" };
    public ContextoModulo? ContenidoAlertasStock => EnAlertasStock ? Modulos : null;
    public ContextoModulo? ContenidoReportes => EnReportes ? Modulos : null;
    public bool EnAprobaciones => Ruta?.Titulo == "Aprobaciones" && Modulos is
    { Sesion.EstaAutenticado: true, Sesion.UsuarioActual.Rol: "r_admin", Sesion.UsuarioActual.SoloLectura: false };
    public ContextoModulo? ContenidoAprobaciones => EnAprobaciones ? Modulos : null;

    private string? RutaConsulta => Ruta?.Titulo switch
    {
        "Respaldos" when Sesion?.EsAdministrador == true => "/respaldos",
        _ => null
    };

    public ICommand AbrirConfiguracionConexion { get; }
    public ICommand AlternarMenu { get; }
    public ICommand IrConfiguracion { get; }
    public ICommand IrAlertas { get; }

    public void NavegarA(string titulo, string? filtroPrestamo = null)
    {
        RutaVisual? destino = Rutas.FirstOrDefault(ruta => string.Equals(ruta.Titulo, titulo, StringComparison.Ordinal));
        if (destino is not null)
        {
            FiltroPrestamoInicial = titulo == "Préstamos" ? filtroPrestamo : null;
            Ruta = destino;
            Notificar(nameof(ContenidoPrestamos));
        }
    }

    public string? FiltroPrestamoInicial
    {
        get => _filtroPrestamoInicial;
        private set => Cambiar(ref _filtroPrestamoInicial, value);
    }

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
                Notificar(nameof(EnPrestamos));
                NotificarAuditoria();
                NotificarModulos();
            }
        }
    }

    public bool EnInicio => Ruta == Inicio;

    public bool EnConfiguracion => Ruta == RutasDisponibles[^1];
    public bool EnAuditoria => Ruta == RutaAuditoria && Auditoria?.PuedeConsultar == true;

    private void NotificarAuditoria()
    {
        if (!EnAuditoria)
        {
            Auditoria?.Desactivar();
        }

        Notificar(nameof(EnAuditoria));
        Notificar(nameof(ContenidoAuditoria));
    }

    public bool EnTrabajadores => Ruta?.Titulo == "Trabajadores" && Modulos?.Sesion.EstaAutenticado == true;
    public bool EnRutaPrestamos => ContenidoPrestamos is not null;
    public bool EnRutaDevoluciones => ContenidoDevoluciones is not null;
    public bool EnPrestamos => Ruta?.Titulo is "Préstamos" or "Devoluciones";
    public bool EnUsuarios => Ruta?.Titulo == "Usuarios" && Modulos?.Sesion.UsuarioActual is
    { Activo: true, Rol: "r_admin", SoloLectura: false } && Modulos.Sesion.EstaAutenticado;

    private void NotificarModulos()
    {
        Notificar(nameof(EnProveedores));
        Notificar(nameof(EnMovimientos));
        Notificar(nameof(ContenidoMovimientos));
        Notificar(nameof(EnCompras));
        Notificar(nameof(ContenidoProveedores));
        Notificar(nameof(ContenidoCompras));
        Notificar(nameof(EnProductos));
        Notificar(nameof(ContenidoProductos));
        Notificar(nameof(EnCatalogos));
        Notificar(nameof(ContenidoCatalogos));
        Notificar(nameof(EnTrabajadores));
        Notificar(nameof(EnUsuarios));
        Notificar(nameof(ContenidoTrabajadores));
        Notificar(nameof(ContenidoUsuarios));
        Notificar(nameof(ContenidoConsulta));
        Notificar(nameof(EnConsulta));
        Notificar(nameof(EnImportacion));
        Notificar(nameof(ContenidoImportacion));
        Notificar(nameof(EnBajas));
        Notificar(nameof(ContenidoBajas));
        Notificar(nameof(EnAlertasStock));
        Notificar(nameof(ContenidoAlertasStock));
        Notificar(nameof(EnReportes));
        Notificar(nameof(ContenidoReportes));
        Notificar(nameof(EnAprobaciones));
        Notificar(nameof(ContenidoAprobaciones));
        Notificar(nameof(ContenidoPrestamos));
        Notificar(nameof(ContenidoDevoluciones));
        Notificar(nameof(EnRutaPrestamos));
        Notificar(nameof(EnRutaDevoluciones));
    }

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
