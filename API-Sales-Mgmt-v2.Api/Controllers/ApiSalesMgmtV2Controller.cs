using Asp.Versioning;
using API_Sales_Mgmt_v2.Application.DTOs;
using API_Sales_Mgmt_v2.Application.Interfaces;
using API_Sales_Mgmt_v2.Application.Mapping;
using Microsoft.AspNetCore.Mvc;

namespace API_Sales_Mgmt_v2.Api.Controllers;

/// <summary>
/// Controller principal de la API de ventas.
/// Expone endpoints de integración para consultar información crediticia
/// (Equifax) y obtener la decisión del modelo de scoring.
/// </summary>
[ApiController]
[Route("api-sales-mgmt-v2/api/v{version:apiVersion}/api-sales-mgmt-v2")]
[ApiVersion(2.0)]
public sealed class ApiSalesMgmtV2Controller : ControllerBase
{
    private readonly IServiceProvider _serviceProvider;

    /// <summary>
    /// Constructor del controller.
    /// </summary>
    /// <param name="serviceProvider">Proveedor de servicios para resolver clientes de integración opcionales.</param>
    public ApiSalesMgmtV2Controller(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <summary>
    /// Consulta información crediticia en Equifax.
    /// </summary>
    /// <remarks>
    /// Este endpoint actúa como proxy hacia la API adapter-equifax: reenvía el documento
    /// y el tipo de documento recibidos y devuelve la respuesta sin modificar su estructura.
    ///
    /// El proceso incluye:
    /// 1. Validación de los datos de entrada (documento y tipo de documento)
    /// 2. Resolución del cliente HTTP de Equifax (opcional, según configuración)
    /// 3. Llamada a la API externa de Equifax
    /// 4. Retorno de la respuesta tal como la envía Equifax
    /// </remarks>
    /// <param name="request">Datos de la consulta: documento y tipo de documento.</param>
    /// <param name="cancellationToken">Token de cancelación para la operación asíncrona.</param>
    /// <returns>Respuesta con la información crediticia consultada.</returns>
    /// <response code="200">Consulta procesada exitosamente. Devuelve la respuesta de Equifax sin cambios.</response>
    /// <response code="400">Datos de entrada inválidos (documento o tipo de documento faltantes).</response>
    /// <response code="401">No autorizado - token JWT inválido o ausente.</response>
    /// <response code="502">Equifax no devolvió una respuesta válida.</response>
    /// <response code="503">Integración Equifax no configurada.</response>
    [HttpPost("consultar-informacion-crediticia")]
    [ProducesResponseType(typeof(EquifaxResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<EquifaxResponse>> ConsultaEquifax(
        [FromBody] EquifaxRequest request,
        CancellationToken cancellationToken)
    {
        var client = _serviceProvider.GetService<IEquifaxClient>();
        if (client is null)
        {
            return Problem(
                title: "Integración Equifax no configurada.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var response = await client.ConsultAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(
                title: "Equifax no devolvió una respuesta válida.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Ok(response);
    }

    /// <summary>
    /// Consulta el modelo de decisión con los atributos obtenidos de Equifax.
    /// </summary>
    /// <remarks>
    /// Este endpoint recibe la respuesta completa de una consulta previa a Equifax,
    /// transforma los atributos al formato requerido por el modelo y devuelve solo
    /// la decisión resultante.
    ///
    /// El proceso incluye:
    /// 1. Mapeo de los atributos de Equifax al request del modelo
    /// 2. Resolución del cliente HTTP del modelo (opcional, según configuración)
    /// 3. Llamada a la API del modelo
    /// 4. Retorno de la decisión
    /// </remarks>
    /// <param name="request">Respuesta completa previamente obtenida de Equifax.</param>
    /// <param name="cancellationToken">Token de cancelación para la operación asíncrona.</param>
    /// <returns>Decisión enviada por el modelo.</returns>
    /// <response code="200">Decisión enviada por el modelo.</response>
    /// <response code="400">Datos de entrada inválidos.</response>
    /// <response code="401">No autorizado - token JWT inválido o ausente.</response>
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
        {
            return Problem(
                title: "Integración del modelo no configurada.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var modelRequest = ModeloRequestMapper.Map(request);
        var response = await client.ConsultAsync(modelRequest, cancellationToken);
        if (string.IsNullOrWhiteSpace(response?.Decision))
        {
            return Problem(
                title: "La API del modelo no devolvió una decisión válida.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Ok(new ModeloResponse { Decision = response.Decision });
    }
}
