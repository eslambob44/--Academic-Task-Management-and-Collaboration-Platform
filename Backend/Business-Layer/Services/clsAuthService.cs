using System.Security.Claims;
using Business_Layer.Constants;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Services;

public class clsAuthService : IAuthService
{
    private readonly IEnumerable<IProfile> _profiles;
    private readonly ITokenService _tokenService;
    private readonly UserManager<IdentityUser<long>> _userManager;

    public clsAuthService(
        IEnumerable<IProfile> profiles,
        ITokenService tokenService,
        UserManager<IdentityUser<long>> userManager)
    {
        _profiles = profiles;
        _tokenService = tokenService;
        _userManager = userManager;
    }

    public async Task<LoginResult> LoginAsync(string userNameOrEmail, string password, string role)
    {
        var profile = _profiles.FirstOrDefault(p => p.GetRole() == role);

        if (profile is null)
        {
            return LoginResult.Failed("InvalidRole", "Unknown role.");
        }

        var (result, found) = await profile.GetProfile(userNameOrEmail, password);

        if (!result.Succeeded || found is null)
        {
            var error = result.Errors.First();
            return LoginResult.Failed(error.Code, error.Description);
        }

        var user = await _userManager.FindByIdAsync(found.UserId.ToString());

        if (user is null)
        {
            return LoginResult.Failed("ProfileNotFound", "No user is linked to this profile.");
        }

        var token = await _tokenService.GenerateTokensAsync(
            user,
            [
                new Claim("profileId", found.Id.ToString()),
                new Claim(clsTokenClaims.IsDeleted, found.IsDeleted ? "true" : "false")
            ]);

        if (token is null)
        {
            return LoginResult.Failed("TokenGenerationFailed", "Could not create the token.");
        }

        return LoginResult.Success(token);
    }

    public async Task<TokenResponse?> RefreshAsync(string refreshToken)
    {
        var userId = await _tokenService.GetUserIdFromRefreshTokenAsync(refreshToken);

        if (userId is null)
        {
            return null;
        }

        var user = await _userManager.FindByIdAsync(userId.Value.ToString());

        if (user is null)
        {
            return null;
        }

        var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();

        if (role is null)
        {
            return null;
        }

        var profile = _profiles.FirstOrDefault(p => p.GetRole() == role);

        if (profile is null)
        {
            return null;
        }

        var (result, found) = await profile.GetByUserId(user.Id);

        if (!result.Succeeded || found is null)
        {
            return null;
        }

        return await _tokenService.RefreshAsync(
            refreshToken,
            [
                new Claim("profileId", found.Id.ToString()),
                new Claim(clsTokenClaims.IsDeleted, found.IsDeleted ? "true" : "false")
            ]);
    }

    public async Task<bool> LogoutAsync(string refreshToken)
    {
        return await _tokenService.RevokeRefreshTokenAsync(refreshToken);
    }
}
