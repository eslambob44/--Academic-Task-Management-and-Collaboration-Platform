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

public class clsDoctorTests
{
    private readonly IDoctorRepository _doctorRepository;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly SignInManager<IdentityUser<long>> _signInManager;
    private readonly clsDoctor _doctor;

    public clsDoctorTests()
    {
        _doctorRepository = Substitute.For<IDoctorRepository>();
        _userManager = CreateUserManager();
        _signInManager = CreateSignInManager(_userManager);
        _doctor = new clsDoctor(_doctorRepository, _userManager, _signInManager);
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

    private static DoctorResponseDTO CreateDto() => new()
    {
        Id = 9,
        UserId = 90,
        AdminId = 5,
        DepartmentId = 3,
        DepartmentName = "Electrical Power",
        Name = "DoctorOne",
        Email = "doctor@example.com",
        EmailConfirmed = true,
        CreatedAtUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)
    };

    private static IdentityUser<long> CreateUser() => new()
    {
        Id = 90,
        UserName = "DoctorOne",
        Email = "doctor@example.com"
    };

    [Fact]
    public void Constructor_StartsIdAtMinusOne()
    {
        Assert.Equal(-1, _doctor.Id);
    }

    [Fact]
    public void GetRole_ReturnsDoctorRole()
    {
        Assert.Equal(clsSystemRoles.Doctor, _doctor.GetRole());
    }

    [Fact]
    public async Task FindById_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _doctorRepository.GetByIdAsync(9).Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var result = await _doctor.findById(9);

        Assert.Same(dto, result);
        await _doctorRepository.Received(1).GetByIdAsync(9);
    }

    [Fact]
    public async Task FindById_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _doctorRepository.GetByIdAsync(5).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var result = await _doctor.findById(5);

        Assert.Null(result);
        await _doctorRepository.Received(1).GetByIdAsync(5);
    }

    [Fact]
    public async Task FindByUserId_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var result = await _doctor.findByUserId(90);

        Assert.Same(dto, result);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task FindByUserId_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var result = await _doctor.findByUserId(90);

        Assert.Null(result);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task FindByEmail_ReturnsRepositoryResult()
    {
        var dto = CreateDto();
        _doctorRepository.GetByEmailAsync("doctor@example.com").Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var result = await _doctor.findByEmail("doctor@example.com");

        Assert.Same(dto, result);
        await _doctorRepository.Received(1).GetByEmailAsync("doctor@example.com");
    }

    [Fact]
    public async Task FindByEmail_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _doctorRepository.GetByEmailAsync("missing@example.com").Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var result = await _doctor.findByEmail("missing@example.com");

        Assert.Null(result);
        await _doctorRepository.Received(1).GetByEmailAsync("missing@example.com");
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserNotFound()
    {
        _userManager.FindByEmailAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("nobody").Returns(Task.FromResult<IdentityUser<long>?>(null));

        var (result, profile) = await _doctor.GetProfile("nobody", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _signInManager.DidNotReceive()
            .CheckPasswordSignInAsync(Arg.Any<IdentityUser<long>>(), Arg.Any<string>(), Arg.Any<bool>());
        await _doctorRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsSuccess_WhenEmailAndPasswordMatch()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("doctor@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var (result, profile) = await _doctor.GetProfile("doctor@example.com", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _signInManager.Received(1).CheckPasswordSignInAsync(user, "P@ssw0rd!", true);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task GetProfile_FallsBackToUserName_WhenEmailLookupFails()
    {
        var user = CreateUser();
        var dto = CreateDto();
        _userManager.FindByEmailAsync("DoctorOne").Returns(Task.FromResult<IdentityUser<long>?>(null));
        _userManager.FindByNameAsync("DoctorOne").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var (result, profile) = await _doctor.GetProfile("DoctorOne", "P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _userManager.Received(1).FindByNameAsync("DoctorOne");
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task GetProfile_ReturnsAccountLocked_WhenLockedOut()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("doctor@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.LockedOut);

        var (result, profile) = await _doctor.GetProfile("doctor@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "AccountLocked");
        Assert.Null(profile);
        await _doctorRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsEmailNotConfirmed_WhenNotAllowed()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("doctor@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.NotAllowed);

        var (result, profile) = await _doctor.GetProfile("doctor@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "EmailNotConfirmed");
        Assert.Null(profile);
        await _doctorRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenPasswordWrong()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("doctor@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "WrongPass!", true).Returns(SignInResult.Failed);

        var (result, profile) = await _doctor.GetProfile("doctor@example.com", "WrongPass!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _doctorRepository.DidNotReceive().GetByUserIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetProfile_ReturnsInvalidCredentials_WhenUserHasNoProfile()
    {
        var user = CreateUser();
        _userManager.FindByEmailAsync("doctor@example.com").Returns(Task.FromResult<IdentityUser<long>?>(user));
        _signInManager.CheckPasswordSignInAsync(user, "P@ssw0rd!", true).Returns(SignInResult.Success);
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var (result, profile) = await _doctor.GetProfile("doctor@example.com", "P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "InvalidCredentials");
        Assert.Null(profile);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfile_WhenFound()
    {
        var dto = CreateDto();
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(dto));

        var (result, profile) = await _doctor.GetByUserId(90);

        Assert.True(result.Succeeded);
        Assert.Same(dto, profile);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task GetByUserId_ReturnsProfileNotFound_WhenMissing()
    {
        _doctorRepository.GetByUserIdAsync(90).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var (result, profile) = await _doctor.GetByUserId(90);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "ProfileNotFound");
        Assert.Null(profile);
        await _doctorRepository.Received(1).GetByUserIdAsync(90);
    }

    [Fact]
    public async Task AddAsync_ReturnsFailed_WhenIdIsMinusOne()
    {
        var result = await _doctor.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "can' add doctor");
        await _doctorRepository.DidNotReceive().AddAsync(Arg.Any<DoctorDto>(), Arg.Any<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddAsync_ReturnsFailed_WhenPasswordIsEmpty(string? password)
    {
        _doctor.CopyFromDto(CreateDto());

        var result = await _doctor.AddAsync(password!);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Description == "password is required");
        await _doctorRepository.DidNotReceive().AddAsync(Arg.Any<DoctorDto>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AddAsync_PassesDtoAndPasswordToRepository()
    {
        _doctor.CopyFromDto(CreateDto());
        _doctorRepository.AddAsync(Arg.Any<DoctorDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((IdentityResult.Success, 90, 42)));

        await _doctor.AddAsync("P@ssw0rd!");

        await _doctorRepository.Received(1).AddAsync(
            Arg.Is<DoctorDto>(d =>
                d.Id == 9 &&
                d.UserId == 90 &&
                d.AdminId == 5 &&
                d.DepartmentId == 3 &&
                d.Name == "DoctorOne" &&
                d.Email == "doctor@example.com"),
            "P@ssw0rd!");
    }

    [Fact]
    public async Task AddAsync_SetsIdFromRepository_OnSuccess()
    {
        _doctor.CopyFromDto(CreateDto());
        _doctorRepository.AddAsync(Arg.Any<DoctorDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((IdentityResult.Success, 90, 42)));

        var result = await _doctor.AddAsync("P@ssw0rd!");

        Assert.True(result.Succeeded);
        Assert.Equal(42, _doctor.Id);
        Assert.Equal(90, _doctor.UserId);
    }

    [Fact]
    public void CopyFromDto_SetsAdminIdAndDepartmentId()
    {
        _doctor.CopyFromDto(CreateDto());

        Assert.Equal(5, _doctor.AdminId);
        Assert.Equal(3, _doctor.DepartmentId);
    }

    [Fact]
    public void CopyFromDtoAndGetDTO_RoundTripEmailConfirmed()
    {
        _doctor.CopyFromDto(CreateDto());

        Assert.True(_doctor.EmailConfirmed);
        Assert.True(_doctor.GetDTO().EmailConfirmed);
    }

    [Fact]
    public async Task GetAll_ReturnsRepositoryList()
    {
        IReadOnlyList<DoctorResponseDTO> doctors = new List<DoctorResponseDTO> { CreateDto() };
        _doctorRepository.GetAllAsync().Returns(Task.FromResult(doctors));

        var result = await _doctor.getAll();

        Assert.Same(doctors, result);
        await _doctorRepository.Received(1).GetAllAsync();
    }

    [Fact]
    public async Task AddAsync_KeepsIdAndReturnsErrors_WhenRepositoryFails()
    {
        _doctor.CopyFromDto(CreateDto());
        var failure = IdentityResult.Failed(new IdentityError
        {
            Code = "DuplicateEmail",
            Description = "Email 'doctor@example.com' is already taken."
        });
        _doctorRepository.AddAsync(Arg.Any<DoctorDto>(), Arg.Any<string>())
            .Returns(Task.FromResult<(IdentityResult, long, long)>((failure, 0, 0)));

        var result = await _doctor.AddAsync("P@ssw0rd!");

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Code == "DuplicateEmail");
        Assert.Equal(9, _doctor.Id);
    }
}
