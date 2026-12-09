using Rerum.Server.Errores;

namespace Rerum.Server.Configuration;

internal sealed class CapturaExclusiva;

internal sealed class VentanaRespaldo
{
    private readonly object _sync = new();
    private int _escrituras;
    private TaskCompletionSource? _drenaje;

    public async Task EjecutarAsync(HttpContext contexto, RequestDelegate siguiente)
    {
        bool captura = contexto.GetEndpoint()?.Metadata.GetMetadata<CapturaExclusiva>() is not null;
        if (!captura && (HttpMethods.IsGet(contexto.Request.Method) || HttpMethods.IsHead(contexto.Request.Method)
            || HttpMethods.IsOptions(contexto.Request.Method)))
        {
            await siguiente(contexto).ConfigureAwait(false);
            return;
        }

        Task? drenaje = null;
        bool admitida;
        lock (_sync)
        {
            admitida = _drenaje is null;
            if (admitida && captura)
            {
                _drenaje = new(TaskCreationOptions.RunContinuationsAsynchronously);
                drenaje = _escrituras == 0 ? Task.CompletedTask : _drenaje.Task;
            }
            else if (admitida)
            {
                _escrituras++;
            }
        }

        if (!admitida)
        {
            await MantenimientoAsync(contexto).ConfigureAwait(false);
            return;
        }

        try
        {
            if (drenaje is not null)
            {
                try
                {
                    await drenaje.WaitAsync(TimeSpan.FromSeconds(30), contexto.RequestAborted).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    await MantenimientoAsync(contexto).ConfigureAwait(false);
                    return;
                }
            }

            await siguiente(contexto).ConfigureAwait(false);
        }
        finally
        {
            lock (_sync)
            {
                if (captura)
                {
                    _drenaje = null;
                }
                else if (--_escrituras == 0)
                {
                    _drenaje?.TrySetResult();
                }
            }
        }
    }

    private static Task MantenimientoAsync(HttpContext contexto)
    {
        contexto.Response.Headers.RetryAfter = "30";
        return ErrorApi.EscribirAsync(contexto, StatusCodes.Status503ServiceUnavailable,
            "captura_en_curso", "Las escrituras están temporalmente suspendidas durante el respaldo. Intente más tarde.");
    }
}
