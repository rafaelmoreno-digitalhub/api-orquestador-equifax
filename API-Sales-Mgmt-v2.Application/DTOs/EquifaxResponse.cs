using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Respuesta de consulta de Equifax.</summary>
public sealed record EquifaxResponse
{
    /// <summary>Identificador de la transacción Equifax.</summary>
    [JsonPropertyName("transactionId")]
    public string TransactionId { get; init; } = string.Empty;

    /// <summary>Estado de la consulta Equifax.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    /// <summary>Información personal y atributos calculados.</summary>
    [JsonPropertyName("interconnectResponse")]
    public EquifaxInterconnectResponse InterconnectResponse { get; init; } = new();

    /// <summary>Identificador original de la transacción.</summary>
    [JsonPropertyName("originalTransactionId")]
    public string OriginalTransactionId { get; init; } = string.Empty;
}

/// <summary>Datos personales y variables retornados por Equifax.</summary>
public sealed record EquifaxInterconnectResponse
{
    /// <summary>Información de la persona consultada.</summary>
    [JsonPropertyName("personalInformation")]
    public EquifaxPersonalInformation PersonalInformation { get; init; } = new();

    /// <summary>Atributos calculados por Equifax, conservados con sus nombres originales.</summary>
    [JsonPropertyName("atributos")]
    public Dictionary<string, JsonElement> Atributos { get; init; } = [];
}

/// <summary>Información personal devuelta por Equifax.</summary>
public sealed record EquifaxPersonalInformation
{
    /// <summary>Número del documento de identidad.</summary>
    [JsonPropertyName("documento")]
    public string Documento { get; init; } = string.Empty;

    /// <summary>Código del tipo de documento.</summary>
    [JsonPropertyName("tipoDocumento")]
    public string TipoDocumento { get; init; } = string.Empty;

    /// <summary>Nombres completos de la persona.</summary>
    [JsonPropertyName("nombres")]
    public string Nombres { get; init; } = string.Empty;
}
