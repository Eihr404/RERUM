using Rerum.Contracts.Comun;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;
using Rerum.Domain.ValueObjects;

namespace Rerum.UnitTests.Dominio;

public sealed class ProductoTests
{
    [Fact]
    public void ValidarRechazaCantidadNegativa()
    {
        Producto producto = CrearProducto();
        producto.CantidadActual = -1;

        Assert.Throws<ReglaNegocioException>(producto.Validar);
    }

    [Fact]
    public void AjustarCantidadRechazaActivoMayorQueUno()
    {
        Producto producto = CrearProducto();

        Assert.Throws<ReglaNegocioException>(() => producto.AjustarCantidad(2));
    }

    [Fact]
    public void RegistrarSalidaNoPermiteStockNegativo()
    {
        Producto producto = CrearProducto();

        Assert.Throws<ReglaNegocioException>(() => producto.RegistrarSalida(2));
        Assert.Equal(1, producto.CantidadActual);
    }

    [Fact]
    public void RegistrarEntradaSumaEnConsumible()
    {
        Producto producto = CrearProducto(tipo: TipoProducto.Consumible, cantidad: 5);

        producto.RegistrarEntrada(3);

        Assert.Equal(8, producto.CantidadActual);
    }

    private static Producto CrearProducto(
        decimal cantidad = 1,
        TipoProducto tipo = TipoProducto.Activo) =>
        new()
        {
            CodigoBarras = "A-001",
            IdCategoria = 1,
            Nombre = "Silla",
            Tipo = tipo,
            CantidadActual = cantidad,
        };
}

public sealed class PrestamoTests
{
    private static readonly DateTimeOffset Salida = new(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-5));

    [Fact]
    public void HoraLimiteCalcula1730DelMismoDia()
    {
        DateTimeOffset limite = HoraLimitePrestamo.Calcular(Salida);

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 17, 30, 0, TimeSpan.FromHours(-5)), limite);
    }

    [Fact]
    public void HoraLimiteRespetaFechaIndicada()
    {
        DateTimeOffset indicada = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(-5));

        DateTimeOffset limite = HoraLimitePrestamo.Calcular(Salida, indicada);

        Assert.Equal(indicada, limite);
    }

    [Fact]
    public void HoraLimitePasaAl1730DelDiaSiguienteSiLaSalidaEsDespuesDe1730()
    {
        DateTimeOffset salida = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(-5));

        DateTimeOffset limite = HoraLimitePrestamo.Calcular(salida);

        Assert.Equal(new DateTimeOffset(2026, 12, 6, 17, 30, 0, TimeSpan.FromHours(-5)), limite);
    }

    [Fact]
    public void HoraLimiteRechazaFechaIndicadaAnteriorALaSalida()
    {
        DateTimeOffset indicada = new(2026, 12, 5, 9, 0, 0, TimeSpan.FromHours(-5));

        Assert.Throws<ReglaNegocioException>(() => HoraLimitePrestamo.Calcular(Salida, indicada));
    }

    [Fact]
    public void DetallePrestamoRechazaConsumible()
    {
        DetallePrestamo detalle = new()
        {
            CodigoBarras = "C-001",
            Cantidad = 1,
            Producto = new Producto
            {
                CodigoBarras = "C-001",
                IdCategoria = 1,
                Nombre = "Papel",
                Tipo = TipoProducto.Consumible,
                CantidadActual = 10,
            },
        };

        Assert.Throws<ReglaNegocioException>(detalle.Validar);
    }

    [Fact]
    public void PrestamoMarcaAtrasoCuandoPasaLaHoraLimite()
    {
        Prestamo prestamo = new()
        {
            FechaHoraSalida = Salida,
            FechaHoraLimite = new DateTimeOffset(2026, 12, 5, 17, 30, 0, TimeSpan.FromHours(-5)),
            Estado = new EstadoPrestamo { Codigo = EstadoPrestamoCodigo.Pendiente },
        };

        Assert.False(prestamo.EstaAtrasado(Salida.AddHours(7)));
        Assert.True(prestamo.EstaAtrasado(Salida.AddHours(8)));
    }
}

public sealed class BajaTests
{
    private static readonly DateTimeOffset Registro = new(2026, 12, 5, 8, 0, 0, TimeSpan.FromHours(-5));

    [Fact]
    public void BajaFisicaSePermiteDentroDe48HorasSinRelaciones()
    {
        Producto producto = CrearProducto();

        Assert.True(producto.PermiteBajaFisica(Registro.AddHours(47), 48, tieneRelaciones: false));
    }

    [Fact]
    public void BajaFisicaSeRechazaDespuesDe48Horas()
    {
        Producto producto = CrearProducto();

        Assert.False(producto.PermiteBajaFisica(Registro.AddHours(49), 48, tieneRelaciones: false));
    }

    [Fact]
    public void BajaFisicaSeRechazaConRelaciones()
    {
        Producto producto = CrearProducto();

        Assert.False(producto.PermiteBajaFisica(Registro.AddHours(1), 48, tieneRelaciones: true));
    }

    private static Producto CrearProducto() => new()
    {
        CodigoBarras = "A-001",
        IdCategoria = 1,
        Nombre = "Silla",
        Tipo = TipoProducto.Activo,
        CantidadActual = 1,
        FechaRegistro = Registro,
    };
}

public sealed class ReglasAprobacionTests
{
    [Fact]
    public void AsistenteDejaSolicitudPendienteYSinAutorizador()
    {
        Assert.Equal(EstadoAprobacion.Pendiente, ReglasAprobacion.EstadoInicial(RolUsuario.Asistente));
        Assert.Null(ReglasAprobacion.AutorizadorInicial(RolUsuario.Asistente, 5));
        Assert.True(ReglasAprobacion.RequiereAprobacion(RolUsuario.Asistente));
    }

    [Fact]
    public void AdministradorRegistraOperacionAprobada()
    {
        Assert.Equal(EstadoAprobacion.Aprobada, ReglasAprobacion.EstadoInicial(RolUsuario.Admin));
        Assert.Equal(5, ReglasAprobacion.AutorizadorInicial(RolUsuario.Admin, 5));
        Assert.False(ReglasAprobacion.RequiereAprobacion(RolUsuario.Admin));
    }

    [Fact]
    public void AsistenteNoPuedeComprarNiCrearProductosNiDarDeBaja()
    {
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarComprar(RolUsuario.Asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarCrearProducto(RolUsuario.Asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarDarBaja(RolUsuario.Asistente));
    }

    [Fact]
    public void AsistenteSoloReponeProductosExistentes()
    {
        ReglasAprobacion.ValidarReposicion(RolUsuario.Asistente, productoExistente: true);

        Assert.Throws<ReglaNegocioException>(
            () => ReglasAprobacion.ValidarReposicion(RolUsuario.Asistente, productoExistente: false));
    }

    [Fact]
    public void CuentaSoloLecturaNoPuedeEscribir()
    {
        Usuario usuario = CrearUsuario();
        usuario.SoloLectura = true;

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarPuedeEscribir(usuario));
    }

    [Fact]
    public void SoloPresidenteCambiaHoraLimite()
    {
        Usuario presidente = CrearUsuario();
        presidente.EsPresidente = true;

        ReglasAprobacion.ValidarPuedeCambiarHoraLimite(presidente);

        Usuario administrador = CrearUsuario();

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarPuedeCambiarHoraLimite(administrador));
    }

    private static Usuario CrearUsuario() => new()
    {
        Id = 1,
        Cedula = "0102030405",
        Nombres = "Usuario de prueba",
        Username = "usuario.prueba",
        PasswordHash = "PBKDF2-SHA256:1:sal:hash",
        Rol = RolUsuario.Admin,
        Activo = true,
    };
}

public sealed class ArchivosTests
{
    [Fact]
    public void RutaDocumentoNormalizaRutaRelativa()
    {
        RutaDocumento ruta = RutaDocumento.Crear(" documentos\\actas/acta.pdf ");

        Assert.Equal("documentos/actas/acta.pdf", ruta.Valor);
    }

    [Theory]
    [InlineData("C:\\documentos\\acta.pdf")]
    [InlineData("../acta.pdf")]
    [InlineData("documentos/../../acta.pdf")]
    public void RutaDocumentoRechazaRutasFueraDeLaCarpeta(string valor)
    {
        Assert.Throws<ReglaNegocioException>(() => RutaDocumento.Crear(valor));
    }

    [Fact]
    public void RutaDocumentoResolverNoSaleDeLaRaiz()
    {
        RutaDocumento ruta = RutaDocumento.Crear("documentos/acta.pdf");
        string raiz = Path.Combine(Path.GetTempPath(), "rerum-documentos");

        string resuelta = ruta.Resolver(raiz);

        Assert.StartsWith(Path.GetFullPath(raiz), resuelta, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("acta.pdf", resuelta, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NombreRespaldoIncluyeFechaYHoraAlFinal()
    {
        NombreRespaldo nombre = NombreRespaldo.Crear(
            1,
            new DateTimeOffset(2026, 12, 4, 22, 15, 0, TimeSpan.FromHours(-5)));

        Assert.Equal("respaldo001-04-12-2026-22-15.dump", nombre.Valor);
    }

    [Fact]
    public void NombreRespaldoRechazaFormatoInvalido()
    {
        Assert.Throws<ReglaNegocioException>(() => NombreRespaldo.Desde("respaldo001.dump"));
        Assert.Throws<ReglaNegocioException>(() => NombreRespaldo.Desde("respaldo001-04-12-2026-22:15.dump"));
    }

    [Fact]
    public void DocumentoExigeUnSoloPadre()
    {
        Documento documento = new()
        {
            NombreArchivo = "acta.pdf",
            Ruta = RutaDocumento.Crear("actas/acta.pdf"),
        };

        Assert.Throws<ReglaNegocioException>(documento.Validar);

        documento.IdMovimiento = 1;
        documento.IdPrestamo = 2;

        Assert.Throws<ReglaNegocioException>(documento.Validar);
    }

    [Fact]
    public void ImportacionExigeTotalesCoherentes()
    {
        Importacion importacion = new()
        {
            NombreArchivo = "inventario.xlsx",
            FilasTotales = 10,
            FilasOk = 8,
            FilasError = 1,
        };

        Assert.Throws<ReglaNegocioException>(importacion.Validar);
    }
}

public sealed class ContratosTests
{
    [Fact]
    public void RespuestaPaginadaCalculaTotalDePaginas()
    {
        RespuestaPaginada<int> respuesta = new()
        {
            Elementos = [1, 2],
            Pagina = 1,
            TamanoPagina = 20,
            Total = 41,
        };

        Assert.Equal(3, respuesta.TotalPaginas);
    }

    [Fact]
    public void SolicitudPaginacionNormalizaValores()
    {
        SolicitudPaginacion solicitud = new() { Pagina = 0, TamanoPagina = 1000 };

        Assert.Equal(1, solicitud.PaginaNormalizada);
        Assert.Equal(SolicitudPaginacion.TamanoMaximo, solicitud.TamanoNormalizado);
    }
}
