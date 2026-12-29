using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Decisión final entregada al consumidor de la API.</summary>
public sealed record ModeloResponse
{
    /// <summary>Decisión calculada por el modelo.</summary>
    [JsonPropertyName("decision")]
    public string Decision { get; init; } = string.Empty;
}
