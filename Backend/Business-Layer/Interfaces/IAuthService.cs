using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(string userNameOrEmail, string password, string role);
    Task<TokenResponse?> RefreshAsync(string refreshToken);
    Task<bool> LogoutAsync(string refreshToken);
}
