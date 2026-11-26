using System.Security.Claims;
using Business_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces;

public interface ITokenService
{
    
    Task<TokenResponse?> GenerateTokensAsync(IdentityUser<long> user, IEnumerable<Claim>? additionalClaims = null);
    Task<TokenResponse?> RefreshAsync(string refreshToken, IEnumerable<Claim>? additionalClaims = null);
    Task<long?> GetUserIdFromRefreshTokenAsync(string refreshToken);
    Task<bool> RevokeRefreshTokenAsync(string refreshToken);
}
