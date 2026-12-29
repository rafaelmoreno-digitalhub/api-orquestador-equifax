using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API_Sales_Mgmt_v2.Application.DTOs;

/// <summary>Documento para consultar la información de Equifax.</summary>
/// <param name="Documento">Número del documento de identidad.</param>
/// <param name="TipoDocumento">Código del tipo de documento.</param>
public sealed record EquifaxRequest(
    [property: JsonPropertyName("documento")]
    [param: Required]
    string Documento,
    [property: JsonPropertyName("tipodocumento")]
    [param: Required]
    string TipoDocumento);
