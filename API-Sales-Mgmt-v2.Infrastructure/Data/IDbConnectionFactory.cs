using System.Data;

namespace API_Sales_Mgmt_v2.Infrastructure.Data;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}
