using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Runtime.CompilerServices;
using Rerum.Contracts.Respaldos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.ViewModels;

internal sealed class RespaldosViewModel(ContextoModulo contexto) : INotifyPropertyChanged
{
    private static readonly TimeSpan PlazoRespaldo = TimeSpan.FromMinutes(50);

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool PuedeEscribir => contexto.Sesion.UsuarioActual is { Rol: "r_admin", Activo: true, SoloLectura: false };

    public bool EsPresidente => contexto.Sesion.UsuarioActual is { EsPresidente: true };

    public bool Ocupado { get; private set; }

    public string Estado { get; private set; } = "";

    public IReadOnlyList<FilaRespaldo> Filas { get; private set; } = [];

    public string Ultimo => Filas.Count == 0 ? "Sin respaldos registrados." : $"Último respaldo: {Filas[0].Descripcion}";

    public Task ConsultarAsync(CancellationToken ct) => EjecutarAsync(null, null, ct);

    public Task CrearAsync(CancellationToken ct) => EjecutarAsync("/respaldos/integral", null, ct);

    public Task VerificarAsync(int id, CancellationToken ct) => EjecutarAsync($"/respaldos/{id}/verificar", null, ct);

    public Task EnsayarAsync(int id, string confirmacion, CancellationToken ct)
        => EjecutarAsync($"/respaldos/{id}/restaurar-prueba", new RestaurarRespaldoRequest { Confirmacion = confirmacion }, ct);

    public async Task ConsultarPoliticaAsync(CancellationToken ct)
    {
        if (!EsPresidente || Ocupado || contexto.Sesion is not { UrlServidor: { } origen, Token: { } token })
        {
            return;
        }

        CambiarOcupacion(true);
        try
        {
            var politica = await contexto.Cliente.EnviarAsync<PoliticaRespaldoDto>(HttpMethod.Get, origen,
                "/respaldos/politica", token, null, ct);
            CambiarEstado(politica is null ? "No se pudo consultar la política."
                : $"Política propuesta: diaria a las {politica.HoraLocal}, retención de {politica.RetencionDias} días. "
                    + "La activación requiere autorización de despliegue.");
        }
        catch (ApiClienteException error)
        {
            CambiarEstado(error.Message);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            CambiarOcupacion(false);
        }
    }

    private async Task EjecutarAsync(string? accion, object? datos, CancellationToken ct)
    {
        if (Ocupado || (accion is not null && !PuedeEscribir)
            || contexto.Sesion is not { UrlServidor: { } origen, Token: { } token })
        {
            return;
        }

        CambiarOcupacion(true);
        CambiarEstado(accion is null ? "Consultando…" : "Operación en curso. Puede tardar varios minutos.");
        try
        {
            string? resultado = accion switch
            {
                null => null,
                "/respaldos/integral" => (await contexto.Cliente.EnviarAsync<RespaldoDto>(
                    HttpMethod.Post, origen, accion, token, null, ct, PlazoRespaldo)) is { } nuevo
                    ? $"Generado: {nuevo.NombreArchivo}." : "El servidor no confirmó la generación.",
                _ when datos is not null => await EnsayarCoreAsync(origen, accion, token, datos, ct),
                _ => (await contexto.Cliente.EnviarAsync<VerificacionRespaldoDto>(
                    HttpMethod.Post, origen, accion, token, null, ct, PlazoRespaldo))?.Mensaje
            };
            var historial = await contexto.Cliente.EnviarAsync<RespaldoDto[]>(HttpMethod.Get, origen, "/respaldos", token, null, ct);
            Filas = historial?.Select(FilaRespaldo.Desde).ToArray() ?? [];
            Notificar(nameof(Filas));
            Notificar(nameof(Ultimo));
            CambiarEstado(resultado ?? (Filas.Count == 0 ? "No hay registros." : $"{Filas.Count} registros."));
        }
        catch (ApiClienteException error)
        {
            CambiarEstado(accion == "/respaldos/integral" ? $"Generación fallida. {error.Message}" : error.Message);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            CambiarOcupacion(false);
        }
    }

    private async Task<string?> EnsayarCoreAsync(Uri origen, string ruta, string token, object datos, CancellationToken ct)
        => (await contexto.Cliente.EnviarAsync<ResultadoEnsayo>(HttpMethod.Post, origen, ruta, token, datos, ct, PlazoRespaldo))?.Mensaje;

    private void CambiarOcupacion(bool valor)
    {
        Ocupado = valor;
        Notificar(nameof(Ocupado));
    }

    private void CambiarEstado(string valor)
    {
        Estado = valor;
        Notificar(nameof(Estado));
    }

    private void Notificar([CallerMemberName] string? propiedad = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propiedad));

    private sealed record ResultadoEnsayo(string Mensaje);

    public sealed record FilaRespaldo(int Id, string Fecha, string Descripcion, string Tipo, long Tamano, string Estado, bool Disponible)
    {
        public static FilaRespaldo Desde(RespaldoDto fila)
        {
            bool integral = fila.NombreArchivo.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            string estado = !fila.Disponible ? "Faltante o ruta inválida"
                : !fila.Verificado ? "Sin comprobación válida"
                : integral ? "Integridad comprobada al registrar o verificar" : "Comprobación de catálogo registrada";
            return new(fila.Id, TimeZoneInfo.ConvertTime(fila.FechaHora, ZonaHorariaCliente.Local)
                .ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), fila.NombreArchivo,
                integral ? "Integral" : "PostgreSQL", fila.TamanoBytes, estado, fila.Disponible);
        }
    }
}
