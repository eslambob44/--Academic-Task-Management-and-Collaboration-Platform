using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Business_Layer.Options;
using Business_Layer.Services;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsTokenServiceTests
{
    private readonly IOptions<clsJwtSettings> _settings;
    private readonly IdentityUser<long> _user;
    private readonly RefreshToken _refreshToken;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly clsTokenService _service;

    public clsTokenServiceTests()
    {
        _settings = Substitute.For<IOptions<clsJwtSettings>>();
        _settings.Value.Returns(new clsJwtSettings
        {
            SigningKey = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            Issuer = "test-issuer",
            Audience = "test-audience",
            ExpiryMinutes = 30,
            RefreshTokenExpirationDays = 30
        });

        _user = new IdentityUser<long>
        {
            Id = 7,
            UserName = "StudentOne",
            Email = "student@example.com"
        };

        _refreshToken = new RefreshToken
        {
            Id = 1,
            UserId = _user.Id,
            TokenHash = "DUMMYHASH",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(1)
        };

        _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
        _refreshTokenRepository.GetByHashAsync(Arg.Any<string>())
            .Returns(Task.FromResult<RefreshToken?>(_refreshToken));
        _refreshTokenRepository.GetByUserIdAsync(Arg.Any<long>())
            .Returns(Task.FromResult<RefreshToken?>(_refreshToken));

        _userManager = Substitute.For<UserManager<IdentityUser<long>>>(
            Substitute.For<IUserStore<IdentityUser<long>>>(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser<long>>(),
            Array.Empty<IUserValidator<IdentityUser<long>>>(),
            Array.Empty<IPasswordValidator<IdentityUser<long>>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            Substitute.For<IServiceProvider>(),
            NullLogger<UserManager<IdentityUser<long>>>.Instance);

        _userManager.FindByIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.FindByNameAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.GetRolesAsync(Arg.Any<IdentityUser<long>>())
            .Returns(Task.FromResult<IList<string>>(new List<string>()));

        _service = new clsTokenService(
            _settings,
            _userManager,
            _refreshTokenRepository);
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    [Fact]
    public async Task GenerateTokensAsync_ThrowsForNullUser()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.GenerateTokensAsync(null!));
    }

    [Fact]
    public async Task GenerateTokensAsync_ReturnsNull_WhenUserIsEmpty()
    {
        var result = await _service.GenerateTokensAsync(new IdentityUser<long>());

        Assert.Null(result);
    }

    [Fact]
    public async Task GenerateTokensAsync_ReturnsNull_WhenUserDoesNotExist()
    {
        _userManager.FindByIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.GenerateTokensAsync(_user);

        Assert.Null(result);
        await _refreshTokenRepository.DidNotReceive().UpdateAsync(Arg.Any<RefreshToken>());
        await _refreshTokenRepository.DidNotReceive().AddAsync(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task GenerateTokensAsync_ReturnsTokenPair_ForValidUser()
    {
        var result = await _service.GenerateTokensAsync(_user);

        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));

        var expectedHash = HashToken(result.RefreshToken);

        await _refreshTokenRepository.Received(1).UpdateAsync(
            Arg.Is<RefreshToken>(t => t.TokenHash == expectedHash));
    }

    [Fact]
    public async Task RefreshAsync_ReturnsNull_ForNullToken()
    {
        var result = await _service.RefreshAsync(null!);

        Assert.Null(result);
        await _refreshTokenRepository.DidNotReceive().DeleteAsync(Arg.Any<RefreshToken>());
        await _refreshTokenRepository.DidNotReceive().UpdateAsync(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task RefreshAsync_Rotates_ForRealToken()
    {
        const string oldToken = "old-token";

        var result = await _service.RefreshAsync(oldToken);

        Assert.NotNull(result);
        Assert.NotEqual(oldToken, result!.RefreshToken);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));

        await _refreshTokenRepository.Received(1).UpdateAsync(
            Arg.Is<RefreshToken>(t => t.TokenHash == HashToken(result.RefreshToken)));
    }

    [Fact]
    public async Task RefreshAsync_ReturnsNull_ForExpiredToken()
    {
        var expired = new RefreshToken
        {
            Id = _refreshToken.Id,
            UserId = _refreshToken.UserId,
            TokenHash = _refreshToken.TokenHash,
            ExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1)
        };

        _refreshTokenRepository.GetByHashAsync(Arg.Any<string>())
            .Returns(Task.FromResult<RefreshToken?>(expired));

        var result = await _service.RefreshAsync("old-token");

        Assert.Null(result);
        await _refreshTokenRepository.Received(1).DeleteAsync(expired);
        await _refreshTokenRepository.DidNotReceive().UpdateAsync(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task RevokeRefreshTokenAsync_DeletesStoredToken()
    {
        const string token = "live-token";

        var result = await _service.RevokeRefreshTokenAsync(token);

        Assert.True(result);
        await _refreshTokenRepository.Received(1).GetByHashAsync(HashToken(token));
        await _refreshTokenRepository.Received(1).DeleteAsync(_refreshToken);
    }

    [Fact]
    public async Task RevokeRefreshTokenAsync_ReturnsFalse_ForBlankToken()
    {
        var result = await _service.RevokeRefreshTokenAsync("   ");

        Assert.False(result);
        await _refreshTokenRepository.DidNotReceive().GetByHashAsync(Arg.Any<string>());
        await _refreshTokenRepository.DidNotReceive().DeleteAsync(Arg.Any<RefreshToken>());
    }

    [Fact]
    public async Task RevokeRefreshTokenAsync_ReturnsFalse_ForUnknownToken()
    {
        _refreshTokenRepository.GetByHashAsync(Arg.Any<string>())
            .Returns(Task.FromResult<RefreshToken?>(null));

        var result = await _service.RevokeRefreshTokenAsync("unknown-token");

        Assert.False(result);
        await _refreshTokenRepository.DidNotReceive().DeleteAsync(Arg.Any<RefreshToken>());
    }
}
