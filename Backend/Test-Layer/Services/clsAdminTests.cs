using Business_Layer.Services;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Test_Layer.Services;

public class clsAdminTests
{
    private readonly IAdminRepository _adminRepository;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly SignInManager<IdentityUser<long>> _signInManager;
    private readonly clsAdmin _admin;

    public clsAdminTests()
    {
        _adminRepository = Substitute.For<IAdminRepository>();
        _userManager = CreateUserManager();
        _signInManager = CreateSignInManager(_userManager);
        _admin = new clsAdmin(_adminRepository, _userManager, _signInManager);
    }

    private static UserManager<IdentityUser<long>> CreateUserManager() =>
        Substitute.For<UserManager<IdentityUser<long>>>(
            Substitute.For<IUserStore<IdentityUser<long>>>(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser<long>>(),
            Array.Empty<IUserValidator<IdentityUser<long>>>(),
            Array.Empty<IPasswordValidator<IdentityUser<long>>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            Substitute.For<IServiceProvider>(),
            NullLogger<UserManager<IdentityUser<long>>>.Instance);

    private static SignInManager<IdentityUser<long>> CreateSignInManager(UserManager<IdentityUser<long>> userManager) =>
        Substitute.For<SignInManager<IdentityUser<long>>>(
            userManager,
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<IUserClaimsPrincipalFactory<IdentityUser<long>>>(),
            Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<IdentityUser<long>>>.Instance,
            Substitute.For<IAuthenticationSchemeProvider>(),
            Substitute.For<IUserConfirmation<IdentityUser<long>>>());

    private static AdminDto CreateDto() => new()
    {
        Id = 3,
        UserId = 30,
        Name = "AdminOne",
        Email = "admin@example.com"
    };

    private static IdentityUser<long> CreateUser() => new()
    {
        Id = 30,
        UserName = "AdminOne",
        Email = "admin@example.com"
    };

    [Fact]
    public void Constructor_StartsIdAtMinusOne()
    {
        Assert.Equal(-1, _admin.Id);
    }

    [Fact]
    public void GetRole_ReturnsAdminRole()
    {
        Assert.Equal(clsSystemRoles.Admin, _admin.GetRole());
    }

    [Fact]
    public async Task FindById_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _adminRepository.GetByIdAsync(3).Returns(Task.FromResult<AdminDto?>(dto));

        var result = await _admin.findById(3);

        Assert.Same(dto, result);
        await _adminRepository.Received(1).GetByIdAsync(3);
    }

    [Fact]
    public async Task FindById_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _adminRepository.GetByIdAsync(5).Returns(Task.FromResult<AdminDto?>(null));

        var result = await _admin.findById(5);

        Assert.Null(result);
        await _adminRepository.Received(1).GetByIdAsync(5);
    }

    [Fact]
    public async Task FindByUserId_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(dto));

        var result = await _admin.findByUserId(30);

        Assert.Same(dto, result);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task FindByUserId_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(null));

        var result = await _admin.findByUserId(30);

        Assert.Null(result);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task FindByEmail_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _adminRepository.GetByEmailAsync("admin@example.com").Returns(Task.FromResult<AdminDto?>(dto));

        var result = await _admin.findByEmail("admin@example.com");

        Assert.Same(dto, result);
        await _adminRepository.Received(1).GetByEmailAsync("admin@example.com");
    }

    [Fact]
    public async Task FindByEmail_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _adminRepository.GetByEmailAsync("missing@example.com").Returns(Task.FromResult<AdminDto?>(null));

        var result = await _admin.findByEmail("missing@example.com");

        Assert.Null(result);
        await _adminRepository.Received(1).GetByEmailAsync("missing@example.com");
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserNotFound()
    {
        _userManager.FindByEmailAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));

        var (result, profile) = await _admin.GetProfile("nobody", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _signInManager.DidNotReceive()
            .CheckPasswordSignInAsync(Arg.Any<IdentityUser<long>>(), Arg.Any<string>(), Arg.Any<bool>());
        await _adminRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsSuccess_WhenEmailAndPasswordMatch()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("admin@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(dto));

        var (result, profile) = await _admin.GetProfile("admin@example.com", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _signInManager.Received(1).CheckPasswordSignInAsync(user, "P@ssw0rd!", true);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task GetProfile_FallsBackToUserName_WhenEmailLookupFails()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("AdminOne").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("AdminOne").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(dto));

        var (result, profile) = await _admin.GetProfile("AdminOne", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _userManager.Received(1).FindByNameAsync("AdminOne");
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task GetProfile_ReturnsAccountLocked_WhenLockedOut()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("admin@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.LockedOut);

        var (result, profile) = await _admin.GetProfile("admin@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "AccountLocked");
        Assert.Null(profile);
        await _adminRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsEmailNotConfirmed_WhenNotAllowed()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("admin@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.NotAllowed);

        var (result, profile) = await _admin.GetProfile("admin@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "EmailNotConfirmed");
        Assert.Null(profile);
        await _adminRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenPasswordWrong()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("admin@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "WrongPass!", true).Returns(SignInResult.Failed);

        var (result, profile) = await _admin.GetProfile("admin@example.com", "WrongPass!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _adminRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserHasNoProfile()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("admin@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(null));

        var (result, profile) = await _admin.GetProfile("admin@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfile_WhenFound()
    {
        var dto = CreateDto();
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(dto));

        var (result, profile) = await _admin.GetByUserId(30);

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfileNotFound_WhenMissing()
    {
        _adminRepository.GetByUserIdAsync(30).Returns(Task.FromResult<AdminDto?>(null));

        var (result, profile) = await _admin.GetByUserId(30);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "ProfileNotFound");
        Assert.Null(profile);
        await _adminRepository.Received(1).GetByUserIdAsync(30);
    }

    [Fact]
    public async Task ChangeEmail_DelegatesToRepository()
    {
        var success = IdentityResult.Success;
        _adminRepository.ChangeEmailAsync(30, "new@example.com").Returns(Task.FromResult(success));

        var result = await _admin.ChangeEmail(30, "new@example.com");

        Assert.Same(success, result);
        await _adminRepository.Received(1).ChangeEmailAsync(30, "new@example.com");
    }

    [Fact]
    public async Task AddAsync_ReturnsFailed_WhenIdIsMinusOne()
    {
        var result = await _admin.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "can' add admin");
        await _adminRepository.DidNotReceive().AddAsync(Arg.Any<AdminDto>(), Arg.Any<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddAsync_ReturnsFailed_WhenPasswordIsEmpty(string? password)
    {
        _admin.CopyFromDto(CreateDto());

        var result = await _admin.AddAsync(password!);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "password is required");
        await _adminRepository.DidNotReceive().AddAsync(Arg.Any<AdminDto>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AddAsync_PassesDtoAndPasswordToRepository()
    {
        _admin.CopyFromDto(CreateDto());
        _adminRepository.AddAsync(Arg.Any<AdminDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long)>((IdentityResult.Success, 42)));

        await _admin.AddAsync("P@ssw0rd!");

        await _adminRepository.Received(1).AddAsync(
            Arg.Is<AdminDto>(d =>
                d.Id == 3 &&
                d.UserId == 30 &&
                d.Name == "AdminOne" &&
                d.Email == "admin@example.com"),
            "P@ssw0rd!");
    }

    [Fact]
    public async Task AddAsync_SetsIdFromRepository_OnSuccess()
    {
        _admin.CopyFromDto(CreateDto());
        _adminRepository.AddAsync(Arg.Any<AdminDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long)>((IdentityResult.Success, 42)));

        var result = await _admin.AddAsync("P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Equal(42, _admin.Id);
    }

    [Fact]
    public async Task AddAsync_KeepsIdAndReturnsErrors_WhenRepositoryFails()
    {
        _admin.CopyFromDto(CreateDto());
        var failure = IdentityResult.Failed(new IdentityError
        {
            Code = "DuplicateEmail",
            Description = "Email 'admin@example.com' is already taken."
        });
        _adminRepository.AddAsync(Arg.Any<AdminDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long)>((failure, 0)));

        var result = await _admin.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "DuplicateEmail");
        Assert.Equal(3, _admin.Id);
    }
}
