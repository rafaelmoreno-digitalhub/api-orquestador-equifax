using Asp.Versioning;
using API_Sales_Mgmt_v2.Application.DTOs;
using API_Sales_Mgmt_v2.Application.Interfaces;
using API_Sales_Mgmt_v2.Application.Mapping;
using Microsoft.AspNetCore.Mvc;

namespace API_Sales_Mgmt_v2.Api.Controllers;

[ApiController]
[Route("api-sales-management-v2/api/v{version:apiVersion}")]
[ApiVersion(2.0)]
public sealed class ApiSalesMgmtV2Controller : ControllerBase
{
    private readonly IServiceProvider _serviceProvider;

    public ApiSalesMgmtV2Controller(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    /// <summary>Consulta información crediticia mediante Equifax.</summary>
    /// <param name="documento">Número del documento de identidad.</param>
    /// <param name="tipoDocumento">Código del tipo de documento.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <response code="200">Respuesta de información crediticia.</response>
    /// <response code="400">Parámetros inválidos.</response>
    /// <response code="401">No autorizado.</response>
    /// <response code="502">Equifax no devolvió una respuesta válida.</response>
    /// <response code="503">Integración Equifax no configurada.</response>
    [HttpGet("informacion-crediticia")]
    [ProducesResponseType(typeof(EquifaxResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<EquifaxResponse>> ConsultaEquifax(
        [FromQuery(Name = "documento")] string documento,
        [FromQuery(Name = "tipoDocumento")] string tipoDocumento,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(documento) || string.IsNullOrWhiteSpace(tipoDocumento))
            return BadRequest(new ProblemDetails
            {
                Title = "Solicitud inválida",
                Detail = "Los parámetros documento y tipoDocumento son obligatorios.",
                Status = StatusCodes.Status400BadRequest
            });

        var client = _serviceProvider.GetService<IEquifaxClient>();
        if (client is null)
            return Problem(title: "Integración Equifax no configurada.", statusCode: StatusCodes.Status503ServiceUnavailable);

        var source = await client.ConsultAsync(new EquifaxRequest(documento, tipoDocumento), cancellationToken);
        if (source is null)
            return Problem(title: "Equifax no devolvió una respuesta válida.", statusCode: StatusCodes.Status502BadGateway);

        return Ok(new EquifaxResponse
        {
            IdTransaccion = source.TransactionId,
            Estado = source.Status,
            IdTransaccionOriginal = source.OriginalTransactionId,
            RespuestaInterconexion = new EquifaxInterconnectResponse
            {
                InformacionPersonal = new EquifaxPersonalInformation
                {
                    Documento = source.InterconnectResponse.PersonalInformation.Documento,
                    TipoDocumento = source.InterconnectResponse.PersonalInformation.TipoDocumento,
                    Nombres = source.InterconnectResponse.PersonalInformation.Nombres
                },
                Atributos = source.InterconnectResponse.Atributos
            }
        });
    }

    /// <summary>Calcula la decisión de scoring con la respuesta crediticia obtenida previamente.</summary>
    /// <param name="request">Respuesta pública de información crediticia.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <response code="200">Decisión calculada.</response>
    /// <response code="400">Datos de entrada inválidos.</response>
    /// <response code="401">No autorizado.</response>
    /// <response code="502">El modelo no devolvió una respuesta válida.</response>
    /// <response code="503">Integración del modelo no configurada.</response>
    [HttpPost("calcular-decision")]
    [ProducesResponseType(typeof(ModeloResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ModeloResponse>> ConsultaModelo(
        [FromBody] EquifaxResponse request,
        CancellationToken cancellationToken)
    {
        var client = _serviceProvider.GetService<IModeloClient>();
        if (client is null)
            return Problem(title: "Integración del modelo no configurada.", statusCode: StatusCodes.Status503ServiceUnavailable);

        var modelRequest = ModeloRequestMapper.Map(request);
        var response = await client.ConsultAsync(modelRequest, cancellationToken);
        if (string.IsNullOrWhiteSpace(response?.Decision))
            return Problem(title: "La API del modelo no devolvió una decisión válida.", statusCode: StatusCodes.Status502BadGateway);

        return Ok(new ModeloResponse { Decision = response.Decision });
    }
}
