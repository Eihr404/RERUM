using System.Text.Json;

namespace Rerum.Application.Auditorias;

public static class ProteccionAuditoria
{
    private static readonly HashSet<string> Campos = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "idUsuario", "idProducto", "idPrestamo", "idProveedor", "idCompra", "idMovimiento",
        "activo", "esPresidente", "soloLectura", "debeCambiarPassword", "intentosFallidos",
        "bloqueadoHasta", "ultimoAcceso", "rol", "estado", "cantidad", "stock", "stockMinimo",
        "precioUnitario", "fechaHora", "sesionesRevocadas", "idSolicitante", "idAprobador",
        "estadoAprobacion", "resuelto", "aprobado", "cantidadActual", "idAutoriza", "idAdmin",
        "fechaHoraSolicitud", "fechaHoraAutorizacion"
    };

    private static readonly HashSet<string> CamposNumericosTalla = new(StringComparer.OrdinalIgnoreCase)
    {
        "idDetalle", "idTrabajador", "idTalla", "cantidadTalla", "cantidadAdquirida"
    };

    private static readonly HashSet<string> CamposFecha = new(StringComparer.OrdinalIgnoreCase)
    {
        "bloqueadoHasta", "ultimoAcceso", "fechaHora", "fechaHoraSolicitud", "fechaHoraAutorizacion"
    };

    public static string? Minimizar(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            using var documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var datos = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var campo in documento.RootElement.EnumerateObject())
            {
                if ((Campos.Contains(campo.Name) && EsValorPermitido(campo))
                    || (CamposNumericosTalla.Contains(campo.Name)
                        && campo.Value.ValueKind == JsonValueKind.Number && campo.Value.TryGetInt32(out int valor) && valor >= 0))
                {
                    datos[campo.Name] = campo.Value;
                }
                else
                {
                    datos["camposOmitidos"] = "[OCULTO]";
                }
            }

            return JsonSerializer.Serialize(datos);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool EsValorPermitido(JsonProperty campo) => campo.Value.ValueKind switch
    {
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null => true,
        JsonValueKind.String when CamposFecha.Contains(campo.Name) => campo.Value.TryGetDateTimeOffset(out _),
        JsonValueKind.String when campo.Name.Equals("rol", StringComparison.OrdinalIgnoreCase)
            => campo.Value.GetString() is "r_admin" or "r_asistente",
        _ => false
    };
}
