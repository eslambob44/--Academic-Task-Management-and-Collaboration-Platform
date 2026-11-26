using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Business_Layer.Services;

public class clsTokenService : ITokenService
{
    private readonly clsJwtSettings _jwtSettings;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly IRefreshTokenRepository _refreshTokenRepository;

    public clsTokenService(
        IOptions<clsJwtSettings> jwtSettings,
        UserManager<IdentityUser<long>> userManager,
        IRefreshTokenRepository refreshTokenRepository)
    {
        _jwtSettings = jwtSettings.Value;
        _userManager = userManager;
        _refreshTokenRepository = refreshTokenRepository;
    }

    private async Task<string> GenerateAccessTokenAsync(IdentityUser<long> user, IEnumerable<Claim>? additionalClaims = null)
    {
        ArgumentNullException.ThrowIfNull(user);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName ?? string.Empty)
        };

        foreach (var role in await _userManager.GetRolesAsync(user))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        if (additionalClaims is not null)
        {
            claims.AddRange(additionalClaims);
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<TokenResponse?> GenerateTokensAsync(IdentityUser<long> user, IEnumerable<Claim>? additionalClaims = null)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (user.Id <= 0 ||
            string.IsNullOrWhiteSpace(user.UserName) ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return null;
        }

        if (await _userManager.FindByIdAsync(user.Id.ToString()) is null)
        {
            return null;
        }

        var accessToken = await GenerateAccessTokenAsync(user, additionalClaims);
        var (refreshToken, refreshTokenExpiresAtUtc) = await GenerateRefreshTokenAsync(user);

        return new TokenResponse
        {
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenExpiresAtUtc
        };
    }

    public async Task<TokenResponse?> RefreshAsync(string refreshToken, IEnumerable<Claim>? additionalClaims = null)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var storedToken = await _refreshTokenRepository.GetByHashAsync(HashToken(refreshToken));

        if (storedToken is null)
        {
            return null;
        }

        if (storedToken.ExpiresAtUtc <= DateTime.UtcNow)
        {
            await _refreshTokenRepository.DeleteAsync(storedToken);
            return null;
        }

        var user = await _userManager.FindByIdAsync(storedToken.UserId.ToString());

        if (user is null)
        {
            await _refreshTokenRepository.DeleteAsync(storedToken);
            return null;
        }

        var (newRefreshToken, refreshTokenExpiresAtUtc) = await GenerateRefreshTokenAsync(user);

        var accessToken = await GenerateAccessTokenAsync(user, additionalClaims);

        return new TokenResponse
        {
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            RefreshToken = newRefreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenExpiresAtUtc
        };
    }

    public async Task<long?> GetUserIdFromRefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var storedToken = await _refreshTokenRepository.GetByHashAsync(HashToken(refreshToken));

        if (storedToken is null)
        {
            return null;
        }

        if (storedToken.ExpiresAtUtc <= DateTime.UtcNow)
        {
            await _refreshTokenRepository.DeleteAsync(storedToken);
            return null;
        }

        if (await _userManager.FindByIdAsync(storedToken.UserId.ToString()) is null)
        {
            await _refreshTokenRepository.DeleteAsync(storedToken);
            return null;
        }

        return storedToken.UserId;
    }

    public async Task<bool> RevokeRefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return false;
        }

        var storedToken = await _refreshTokenRepository.GetByHashAsync(HashToken(refreshToken));

        if (storedToken is null)
        {
            return false;
        }

        await _refreshTokenRepository.DeleteAsync(storedToken);
        return true;
    }

    private async Task<(string RefreshToken, DateTime ExpiresAtUtc)> GenerateRefreshTokenAsync(IdentityUser<long> user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var refreshToken = CreateRandomRefreshToken();
        var refreshTokenHash = HashToken(refreshToken);
        var refreshTokenExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);

        var existingToken = await _refreshTokenRepository.GetByUserIdAsync(user.Id);

        if (existingToken is null)
        {
            await _refreshTokenRepository.AddAsync(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = refreshTokenHash,
                ExpiresAtUtc = refreshTokenExpiresAtUtc
            });
        }
        else
        {
            existingToken.TokenHash = refreshTokenHash;
            existingToken.ExpiresAtUtc = refreshTokenExpiresAtUtc;
            await _refreshTokenRepository.UpdateAsync(existingToken);
        }

        return (refreshToken, refreshTokenExpiresAtUtc);
    }

    private static string CreateRandomRefreshToken() =>
        Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
