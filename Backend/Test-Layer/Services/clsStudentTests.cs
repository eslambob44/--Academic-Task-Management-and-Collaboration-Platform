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

public class clsStudentTests
{
    private readonly IStudentRepository _studentRepository;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly SignInManager<IdentityUser<long>> _signInManager;
    private readonly clsStudent _student;

    public clsStudentTests()
    {
        _studentRepository = Substitute.For<IStudentRepository>();
        _userManager = CreateUserManager();
        _signInManager = CreateSignInManager(_userManager);
        _student = new clsStudent(_studentRepository, _userManager, _signInManager);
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

    private static StudentDto CreateDto() => new()
    {
        Id = 7,
        UserId = 70,
        Name = "StudentOne",
        Email = "student@example.com",
        DepartmentId = 3
    };

    private static IdentityUser<long> CreateUser() => new()
    {
        Id = 70,
        UserName = "StudentOne",
        Email = "student@example.com"
    };

    [Fact]
    public void Constructor_StartsIdAtMinusOne()
    {
        Assert.Equal(-1, _student.Id);
    }

    [Fact]
    public void GetRole_ReturnsStudentRole()
    {
        Assert.Equal(clsSystemRoles.Student, _student.GetRole());
    }

    [Fact]
    public async Task FindById_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _studentRepository.GetByIdAsync(7).Returns(Task.FromResult<StudentDto?>(dto));

        var result = await _student.findById(7);

        Assert.Same(dto, result);
        await _studentRepository.Received(1).GetByIdAsync(7);
    }

    [Fact]
    public async Task FindById_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _studentRepository.GetByIdAsync(5).Returns(Task.FromResult<StudentDto?>(null));

        var result = await _student.findById(5);

        Assert.Null(result);
        await _studentRepository.Received(1).GetByIdAsync(5);
    }

    [Fact]
    public async Task FindByUserId_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(dto));

        var result = await _student.findByUserId(70);

        Assert.Same(dto, result);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task FindByUserId_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(null));

        var result = await _student.findByUserId(70);

        Assert.Null(result);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task FindByEmail_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _studentRepository.GetByEmailAsync("student@example.com").Returns(Task.FromResult<StudentDto?>(dto));

        var result = await _student.findByEmail("student@example.com");

        Assert.Same(dto, result);
        await _studentRepository.Received(1).GetByEmailAsync("student@example.com");
    }

    [Fact]
    public async Task FindByEmail_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _studentRepository.GetByEmailAsync("missing@example.com").Returns(Task.FromResult<StudentDto?>(null));

        var result = await _student.findByEmail("missing@example.com");

        Assert.Null(result);
        await _studentRepository.Received(1).GetByEmailAsync("missing@example.com");
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserNotFound()
    {
        _userManager.FindByEmailAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));

        var (result, profile) = await _student.GetProfile("nobody", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _signInManager.DidNotReceive()
            .CheckPasswordSignInAsync(Arg.Any<IdentityUser<long>>(), Arg.Any<string>(), Arg.Any<bool>());
        await _studentRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsSuccess_WhenEmailAndPasswordMatch()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("student@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(dto));

        var (result, profile) = await _student.GetProfile("student@example.com", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _signInManager.Received(1).CheckPasswordSignInAsync(user, "P@ssw0rd!", true);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task GetProfile_FallsBackToUserName_WhenEmailLookupFails()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("StudentOne").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("StudentOne").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(dto));

        var (result, profile) = await _student.GetProfile("StudentOne", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _userManager.Received(1).FindByNameAsync("StudentOne");
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task GetProfile_ReturnsAccountLocked_WhenLockedOut()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("student@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.LockedOut);

        var (result, profile) = await _student.GetProfile("student@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "AccountLocked");
        Assert.Null(profile);
        await _studentRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsEmailNotConfirmed_WhenNotAllowed()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("student@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.NotAllowed);

        var (result, profile) = await _student.GetProfile("student@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "EmailNotConfirmed");
        Assert.Null(profile);
        await _studentRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenPasswordWrong()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("student@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "WrongPass!", true).Returns(SignInResult.Failed);

        var (result, profile) = await _student.GetProfile("student@example.com", "WrongPass!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _studentRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserHasNoProfile()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("student@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(null));

        var (result, profile) = await _student.GetProfile("student@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfile_WhenFound()
    {
        var dto = CreateDto();
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(dto));

        var (result, profile) = await _student.GetByUserId(70);

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfileNotFound_WhenMissing()
    {
        _studentRepository.GetByUserIdAsync(70).Returns(Task.FromResult<StudentDto?>(null));

        var (result, profile) = await _student.GetByUserId(70);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "ProfileNotFound");
        Assert.Null(profile);
        await _studentRepository.Received(1).GetByUserIdAsync(70);
    }

    [Fact]
    public async Task AddAsync_ReturnsFailed_WhenIdIsMinusOne()
    {
        var result = await _student.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "can' add student");
        await _studentRepository.DidNotReceive().AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddAsync_ReturnsFailed_WhenPasswordIsEmpty(string? password)
    {
        _student.CopyFromDto(CreateDto());

        var result = await _student.AddAsync(password!);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "password is required");
        await _studentRepository.DidNotReceive().AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AddAsync_PassesDtoAndPasswordToRepository()
    {
        _student.CopyFromDto(CreateDto());
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((IdentityResult.Success, 70, 42)));

        await _student.AddAsync("P@ssw0rd!");

        await _studentRepository.Received(1).AddAsync(
            Arg.Is<StudentDto>(d =>
                d.Id == 7 &&
                d.UserId == 70 &&
                d.Name == "StudentOne" &&
                d.Email == "student@example.com"),
            "P@ssw0rd!");
    }

    [Fact]
    public async Task AddAsync_SetsIdFromRepository_OnSuccess()
    {
        _student.CopyFromDto(CreateDto());
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((IdentityResult.Success, 70, 42)));

        var result = await _student.AddAsync("P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Equal(42, _student.Id);
    }

    [Fact]
    public void CopyFromDto_SetsUserId()
    {
        _student.CopyFromDto(CreateDto());

        Assert.Equal(70, _student.UserId);
    }

    [Fact]
    public void CopyFromDto_And_GetDTO_PreservesDepartmentId()
    {
        _student.CopyFromDto(CreateDto());

        var dto = _student.GetDTO();

        Assert.Equal(3, dto.DepartmentId);
    }

    [Fact]
    public async Task AddAsync_SetsUserIdFromRepository_OnSuccess()
    {
        _student.CopyFromDto(CreateDto());
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((IdentityResult.Success, 70, 42)));

        var result = await _student.AddAsync("P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Equal(70, _student.UserId);
    }

    [Fact]
    public async Task DeleteIfUnconfirmedAsync_DelegatesToRepository()
    {
        _studentRepository.DeleteIfUnconfirmedAsync(70).Returns(Task.FromResult(true));

        var result = await _student.DeleteIfUnconfirmedAsync(70);

        Assert.True(result);
        await _studentRepository.Received(1).DeleteIfUnconfirmedAsync(70);
    }

    [Fact]
    public async Task AddAsync_KeepsIdAndReturnsErrors_WhenRepositoryFails()
    {
        _student.CopyFromDto(CreateDto());
        var failure = IdentityResult.Failed(new IdentityError
        {
            Code = "DuplicateEmail",
            Description = "Email 'student@example.com' is already taken."
        });
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((failure, 0, 0)));

        var result = await _student.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "DuplicateEmail");
        Assert.Equal(7, _student.Id);
    }

    // ---------- ChangePasswordAsync ----------

    [Fact]
    public async Task ChangePasswordAsync_ReturnsInvalidRequest_WhenInputIsInvalid()
    {
        var result = await _student.ChangePasswordAsync(0, "OldPass1!", "NewPass1!");
        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _studentRepository.DidNotReceive().ChangePasswordAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsInvalidRequest_WhenCurrentPasswordIsBlank()
    {
        var result = await _student.ChangePasswordAsync(9, "", "NewPass1!");
        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsInvalidRequest_WhenNewPasswordIsBlank()
    {
        var result = await _student.ChangePasswordAsync(9, "OldPass1!", "");
        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsStudentNotFound_WhenStudentIsMissing()
    {
        _studentRepository.GetByIdAsync(99).Returns(Task.FromResult<StudentDto?>(null));

        var result = await _student.ChangePasswordAsync(99, "OldPass1!", "NewPass1!");

        Assert.False(result.Succeeded);
        Assert.Equal("StudentNotFound", result.ErrorCode);
        await _studentRepository.DidNotReceive().ChangePasswordAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangePasswordAsync_SurfacesError_WhenCurrentPasswordIsWrong()
    {
        var dto = CreateDto();
        _studentRepository.GetByIdAsync(9).Returns(Task.FromResult<StudentDto?>(dto));

        var identityFailure = IdentityResult.Failed(new IdentityError
        {
            Code = "PasswordMismatch",
            Description = "Incorrect password."
        });
        _studentRepository.ChangePasswordAsync(9, "WrongPass1!", "NewPass1!")
            .Returns(Task.FromResult(identityFailure));

        var result = await _student.ChangePasswordAsync(9, "WrongPass1!", "NewPass1!");

        Assert.False(result.Succeeded);
        Assert.Equal("PasswordMismatch", result.ErrorCode);
        Assert.Equal("Incorrect password.", result.Description);
        await _studentRepository.Received(1).ChangePasswordAsync(9, "WrongPass1!", "NewPass1!");
    }

    [Fact]
    public async Task ChangePasswordAsync_Succeeds_AndPassesBothPasswords()
    {
        var dto = CreateDto();
        _studentRepository.GetByIdAsync(9).Returns(Task.FromResult<StudentDto?>(dto));
        _studentRepository.ChangePasswordAsync(9, "OldPass1!", "NewPass1!")
            .Returns(Task.FromResult(IdentityResult.Success));

        var result = await _student.ChangePasswordAsync(9, "OldPass1!", "NewPass1!");

        Assert.True(result.Succeeded);
        await _studentRepository.Received(1).ChangePasswordAsync(9, "OldPass1!", "NewPass1!");
    }
}
