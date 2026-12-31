using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Contrato original recibido desde el adaptador Equifax.</summary>
public sealed record EquifaxProviderResponse
{
    [JsonPropertyName("transactionId")]
    public string TransactionId { get; init; } = string.Empty;
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;
    [JsonPropertyName("interconnectResponse")]
    public EquifaxProviderInterconnectResponse InterconnectResponse { get; init; } = new();
    [JsonPropertyName("originalTransactionId")]
    public string OriginalTransactionId { get; init; } = string.Empty;
}

public sealed record EquifaxProviderInterconnectResponse
{
    [JsonPropertyName("personalInformation")]
    public EquifaxProviderPersonalInformation PersonalInformation { get; init; } = new();
    [JsonPropertyName("atributos")]
    public Dictionary<string, JsonElement> Atributos { get; init; } = [];
}

public sealed record EquifaxProviderPersonalInformation
{
    [JsonPropertyName("documento")]
    public string Documento { get; init; } = string.Empty;
    [JsonPropertyName("tipoDocumento")]
    public string TipoDocumento { get; init; } = string.Empty;
    [JsonPropertyName("nombres")]
    public string Nombres { get; init; } = string.Empty;
}