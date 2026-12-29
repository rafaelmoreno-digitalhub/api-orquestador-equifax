using System.Text.Json;
using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Request enviado a la API del modelo (POST /evaluar).</summary>
public sealed record ModeloRequest
{
    /// <summary>Número de documento de identidad.</summary>
    [JsonPropertyName("dni")]
    public string Dni { get; init; } = string.Empty;

    /// <summary>Variables de entrada del modelo, incluyendo datos geo-comerciales.</summary>
    [JsonPropertyName("variables")]
    public Dictionary<string, JsonElement?> Variables { get; init; } = [];
}
