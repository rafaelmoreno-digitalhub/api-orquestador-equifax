using API_Sales_Mgmt_v2.Application.DTOs;

namespace API_Sales_Mgmt_v2.Application.Interfaces;

public interface IModeloClient
{
    Task<ModeloResponse?> ConsultAsync(ModeloRequest request, CancellationToken cancellationToken = default);
}
