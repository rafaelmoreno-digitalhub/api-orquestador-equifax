using API_Sales_Mgmt_v2.Application.DTOs;
using API_Sales_Mgmt_v2.Application.Interfaces;

namespace API_Sales_Mgmt_v2.Infrastructure.Http;

public sealed class EquifaxHttpClient : HttpServiceBase, IEquifaxClient
{
    private readonly string _endpoint;

    public EquifaxHttpClient(string baseUrl, string endpoint)
        : base(baseUrl)
    {
        _endpoint = endpoint;
    }

    public Task<EquifaxResponse?> ConsultAsync(
        EquifaxRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<EquifaxRequest, EquifaxResponse>(_endpoint, request, cancellationToken);
}
