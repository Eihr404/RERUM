using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Aprobaciones;
using Rerum.Application.Bajas;
using Rerum.Application.Catalogos;
using Rerum.Application.Compras;
using Rerum.Application.Configuration;
using Rerum.Application.Exportacion;
using Rerum.Application.Importaciones;
using Rerum.Application.Indicadores;
using Rerum.Application.Movimientos;
using Rerum.Application.Operaciones;
using Rerum.Application.Prestamos;
using Rerum.Application.Productos;
using Rerum.Application.Proveedores;
using Rerum.Application.Respaldos;
using Rerum.Application.Trabajadores;
using Rerum.Application.Usuarios;
using Rerum.Infrastructure.Archivos;
using Rerum.Infrastructure.Exportacion;
using Rerum.Infrastructure.Importaciones;
using Rerum.Infrastructure.Indicadores;
using Rerum.Infrastructure.Respaldos;
using Rerum.Server.Configuration;

namespace Rerum.Server.Autorizacion;

/// <summary>Registra políticas y servicios transversales de autorización.</summary>
public static class AutorizacionDependencyInjection
{
    public static IServiceCollection AgregarAutorizacionRerum(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);

        servicios.AddAuthorization(PoliticasRerum.Configurar);
        servicios.AddScoped<IAprobacionesService, AprobacionesService>();
        servicios.AddScoped<IUsuariosAdministracionService, UsuariosAdministracionService>();
        servicios.AddScoped<ITrabajadoresService, TrabajadoresService>();
        servicios.AddScoped<MovimientosService>();
        servicios.AddScoped<DocumentosOperacionesService>();
        servicios.AddScoped<IAlmacenDocumental>(proveedor =>
        {
            int limite = proveedor.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
                .GetValue("Archivos:MaximoDocumentoBytes", 5 * 1024 * 1024);
            return new Rerum.Infrastructure.Archivos.AlmacenDocumental(proveedor.GetRequiredService<RutasServidor>(),
                proveedor.GetRequiredService<IComprobadorArchivos>(), Math.Clamp(limite, 1, Rerum.Infrastructure.Archivos.AlmacenDocumental.MaximoAbsolutoBytes));
        });
        servicios.AddScoped<CatalogosInventarioService>();
        servicios.AddScoped<ProductosService>();
        servicios.AddScoped<ProveedoresService>();
        servicios.AddScoped<ComprasService>();

        servicios.AddSingleton(proveedor => ZonaHorariaRerum.Desde(
            proveedor.GetRequiredService<IConfiguration>()[ZonaHorariaRerum.ClaveConfiguracion]));
        servicios.AddSingleton(proveedor => proveedor.GetRequiredService<IConfiguration>()
            .GetSection(PrestamosOptions.SectionName)
            .Get<PrestamosOptions>() ?? new PrestamosOptions());
        servicios.AddSingleton(proveedor =>
        {
            RutasAlmacenamiento rutas = proveedor.GetRequiredService<RutasAlmacenamiento>();
            return new RutasServidor(rutas.Documentos, rutas.Respaldos);
        });
        servicios.AddSingleton<IComprobadorArchivos, ComprobadorArchivosSistema>();
        servicios.AddScoped<IPrestamosService, PrestamosService>();
        servicios.AddSingleton(proveedor => proveedor.GetRequiredService<IConfiguration>()
            .GetSection(BajaFisicaOptions.SectionName)
            .Get<BajaFisicaOptions>() ?? new BajaFisicaOptions());
        servicios.AddScoped<IBajasService, BajasService>();
        servicios.AddSingleton(proveedor => proveedor.GetRequiredService<IConfiguration>()
            .GetSection(ImportacionOptions.SectionName)
            .Get<ImportacionOptions>() ?? new ImportacionOptions());
        servicios.AddSingleton<ILectorInventarioExcel, LectorInventarioExcel>();
        servicios.AddScoped<IImportacionService, ImportacionService>();
        servicios.AddSingleton(proveedor => proveedor.GetRequiredService<IConfiguration>()
            .GetSection(RespaldosOptions.SectionName)
            .Get<RespaldosOptions>() ?? new RespaldosOptions());
        servicios.AddSingleton(proveedor => new HerramientasRespaldoPostgres(
            proveedor.GetRequiredService<IConfiguration>().GetConnectionString("Rerum"),
            proveedor.GetRequiredService<RespaldosOptions>(),
            proveedor.GetRequiredService<IConfiguration>().GetConnectionString("RerumMantenimiento")));
        servicios.AddSingleton<IHerramientasRespaldo>(proveedor => proveedor.GetRequiredService<HerramientasRespaldoPostgres>());
        servicios.AddScoped<ICapturaIntegral, CapturaIntegral>();
        servicios.AddScoped<RespaldosService>();
        servicios.AddScoped<IRespaldosService>(proveedor => proveedor.GetRequiredService<RespaldosService>());
        servicios.AddScoped<IIndicadoresService, IndicadoresService>();
        servicios.AddSingleton<IExportadorExcel, ExportadorExcelClosedXml>();

        return servicios;
    }
}
