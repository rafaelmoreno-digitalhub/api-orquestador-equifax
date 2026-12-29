namespace API_Sales_Mgmt_v2.Application.Interfaces;

public interface IJwtProvider
{
    string GenerateToken(string userId, string email, string role);
}
