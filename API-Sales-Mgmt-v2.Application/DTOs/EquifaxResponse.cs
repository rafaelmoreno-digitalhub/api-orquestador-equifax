using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Respuesta pública de consulta crediticia.</summary>
public sealed record EquifaxResponse
{
    [JsonPropertyName("idTransaccion")]
    public string IdTransaccion { get; init; } = string.Empty;

    [JsonPropertyName("estado")]
    public string Estado { get; init; } = string.Empty;

    [JsonPropertyName("respuestaInterconexion")]
    public EquifaxInterconnectResponse RespuestaInterconexion { get; init; } = new();

    [JsonPropertyName("idTransaccionOriginal")]
    public string IdTransaccionOriginal { get; init; } = string.Empty;
}

public sealed record EquifaxInterconnectResponse
{
    [JsonPropertyName("informacionPersonal")]
    public EquifaxPersonalInformation InformacionPersonal { get; init; } = new();

    [JsonPropertyName("atributos")]
    public Dictionary<string, JsonElement> Atributos { get; init; } = [];
}

public sealed record EquifaxPersonalInformation
{
    [JsonPropertyName("documento")]
    public string Documento { get; init; } = string.Empty;

    [JsonPropertyName("tipoDocumento")]
    public string TipoDocumento { get; init; } = string.Empty;

    [JsonPropertyName("nombres")]
    public string Nombres { get; init; } = string.Empty;
}
