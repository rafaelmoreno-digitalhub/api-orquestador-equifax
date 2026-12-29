using API_Sales_Mgmt_v2.Application.DTOs;

namespace API_Sales_Mgmt_v2.Application.Interfaces;

public interface IEquifaxClient
{
    Task<EquifaxProviderResponse?> ConsultAsync(EquifaxRequest request, CancellationToken cancellationToken = default);
}
