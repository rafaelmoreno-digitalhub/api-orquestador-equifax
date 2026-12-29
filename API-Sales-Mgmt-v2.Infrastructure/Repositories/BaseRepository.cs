using API_Sales_Mgmt_v2.Infrastructure.Data;

namespace API_Sales_Mgmt_v2.Infrastructure.Repositories;

public abstract class BaseRepository
{
    protected readonly IDbConnectionFactory ConnectionFactory;

    protected BaseRepository(IDbConnectionFactory connectionFactory)
    {
        ConnectionFactory = connectionFactory;
    }
}
