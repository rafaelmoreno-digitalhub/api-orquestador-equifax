using API_Sales_Mgmt_v2.Application.DTOs;
using API_Sales_Mgmt_v2.Application.Interfaces;

namespace API_Sales_Mgmt_v2.Infrastructure.Http;

public sealed class ModeloHttpClient : HttpServiceBase, IModeloClient
{
    private readonly string _endpoint;

    public ModeloHttpClient(string baseUrl, string endpoint)
        : base(baseUrl)
    {
        _endpoint = endpoint;
    }

    public Task<ModeloResponse?> ConsultAsync(
        ModeloRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<ModeloRequest, ModeloResponse>(_endpoint, request, cancellationToken);
}
