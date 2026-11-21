using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsStudentRegistrationServiceTests
{
    private const long UserId = 7;
    private const string ConfirmationLink = "https://test.local/api/student/confirm-email?userId=7&token=abc";

    private readonly IStudentRepository _studentRepository;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IEmailConfirmationLinkFactory _linkFactory;
    private readonly IdentityUser<long> _user;
    private readonly clsStudentRegistrationService _service;

    public clsStudentRegistrationServiceTests()
    {
        _studentRepository = Substitute.For<IStudentRepository>();
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult((Result: IdentityResult.Success, UserId: UserId, StudentId: 1L)));

        _user = new IdentityUser<long>
        {
            Id = UserId,
            UserName = "StudentOne",
            Email = "student@example.com"
        };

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
        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.ConfirmEmailAsync(Arg.Any<IdentityUser<long>>(), Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Success));

        _emailSender = Substitute.For<IEmailSender>();
        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();

        _linkFactory = Substitute.For<IEmailConfirmationLinkFactory>();
        _linkFactory.CreateLinkAsync(Arg.Any<IdentityUser<long>>())
            .Returns(Task.FromResult(ConfirmationLink));

        var options = Substitute.For<IOptions<clsEmailConfirmationSettings>>();
        options.Value.Returns(new clsEmailConfirmationSettings
        {
            BaseUrl = "https://test.local",
            ConfirmPath = "/api/student/confirm-email",
            AccountLifetimeMinutes = 20
        });

        _service = new clsStudentRegistrationService(
            _studentRepository,
            _userManager,
            _emailSender,
            _backgroundJobClient,
            _linkFactory,
            options);
    }

    [Theory]
    [InlineData(null, "student@example.com", "P@ssw0rd123")]
    [InlineData("", "student@example.com", "P@ssw0rd123")]
    [InlineData("   ", "student@example.com", "P@ssw0rd123")]
    [InlineData("StudentOne", null, "P@ssw0rd123")]
    [InlineData("StudentOne", "", "P@ssw0rd123")]
    [InlineData("StudentOne", "student@example.com", null)]
    [InlineData("StudentOne", "student@example.com", "")]
    [InlineData("StudentOne", "student@example.com", " ")]
    public async Task RegisterAsync_ReturnsInvalidRequest_ForBlankFields(
        string? userName,
        string? email,
        string? password)
    {
        var result = await _service.RegisterAsync(userName!, email!, password!);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _studentRepository.DidNotReceive().AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>());
    }

    [Fact]
    public async Task RegisterAsync_ReturnsRegistrationFailed_WhenRepositoryFails()
    {
        RejectRegistration("DefaultError", "An unexpected error occurred.");

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123");

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Equal("An unexpected error occurred.", result.Description);
        await _userManager.DidNotReceive().FindByIdAsync(Arg.Any<string>());
        await _linkFactory.DidNotReceive().CreateLinkAsync(Arg.Any<IdentityUser<long>>());
        Assert.Empty(CapturedJobs());
    }

    [Theory]
    [InlineData("DuplicateUserName", "Username 'StudentOne' is already taken.")]
    [InlineData("DuplicateEmail", "Email 'student@example.com' is already taken.")]
    public async Task RegisterAsync_ReturnsRegistrationFailed_WhenUserNameOrEmailIsDuplicated(
        string errorCode,
        string errorDescription)
    {
        RejectRegistration(errorCode, errorDescription);

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123");

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Contains(errorDescription, result.Description);
        Assert.Contains("already taken", result.Description);

        await _linkFactory.DidNotReceive().CreateLinkAsync(Arg.Any<IdentityUser<long>>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RegisterAsync_ReturnsRegistrationFailed_WhenCreatedUserCannotBeLoaded()
    {
        _userManager.FindByIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123");

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Equal("The account could not be created.", result.Description);
        await _linkFactory.DidNotReceive().CreateLinkAsync(Arg.Any<IdentityUser<long>>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RegisterAsync_QueuesConfirmationEmail_OnSuccess()
    {
        var result = await _service.RegisterAsync(" StudentOne ", " student@example.com ", "P@ssw0rd123");

        Assert.True(result.Succeeded);

        await _studentRepository.Received(1).AddAsync(
            Arg.Is<StudentDto>(dto => dto.Name == "StudentOne" && dto.Email == "student@example.com"),
            "P@ssw0rd123");
        await _linkFactory.Received(1).CreateLinkAsync(_user);

        var emailJob = Assert.Single(CapturedJobs(), IsConfirmationEmail);
        Assert.Equal("student@example.com", emailJob.Args[0]);
        Assert.Equal("Confirm your email address", emailJob.Args[1]);
        Assert.Contains("within 20 minutes", emailJob.Args[2]!.ToString()!);
    }

    [Fact]
    public async Task RegisterAsync_SchedulesDeletionJob_WithConfiguredLifetime()
    {
        var before = DateTime.UtcNow;
        await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123");
        var after = DateTime.UtcNow;

        var deletionJob = Assert.Single(CapturedJobs(), job => job.Type == typeof(IStudentRegistrationService));
        Assert.Equal(nameof(IStudentRegistrationService.DeleteIfUnconfirmedAsync), deletionJob.Method.Name);
        Assert.Equal(UserId, deletionJob.Args[0]);

        var scheduledState = Assert.IsType<ScheduledState>(CapturedStates().Single(state => state is ScheduledState));
        Assert.InRange(scheduledState.EnqueueAt, before.AddMinutes(20), after.AddMinutes(20));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ResendConfirmationAsync_ReturnsInvalidEmail_ForBlankEmail(string? email)
    {
        var result = await _service.ResendConfirmationAsync(email!);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidEmail", result.ErrorCode);
        await _userManager.DidNotReceive().FindByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsSuccess_AndSendsNothing_WhenUserUnknown()
    {
        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.ResendConfirmationAsync("unknown@example.com");

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsSuccess_AndSendsNothing_WhenAlreadyConfirmed()
    {
        _user.EmailConfirmed = true;

        var result = await _service.ResendConfirmationAsync("student@example.com");

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);
        await _linkFactory.DidNotReceive().CreateLinkAsync(Arg.Any<IdentityUser<long>>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task ResendConfirmationAsync_SendsNewLink_ForUnconfirmedUser()
    {
        _user.EmailConfirmed = false;

        var result = await _service.ResendConfirmationAsync(" Student@Example.COM ");

        Assert.True(result.Succeeded);
        await _userManager.Received(1).FindByEmailAsync("student@example.com");
        await _linkFactory.Received(1).CreateLinkAsync(_user);

        var emailJob = Assert.Single(CapturedJobs());
        Assert.True(IsConfirmationEmail(emailJob));
        Assert.Equal("student@example.com", emailJob.Args[0]);
    }

    [Fact]
    public async Task ResendConfirmationAsync_DoesNotScheduleAnotherDeletion()
    {
        _user.EmailConfirmed = false;

        await _service.ResendConfirmationAsync("student@example.com");

        Assert.DoesNotContain(CapturedJobs(), job => job.Type == typeof(IStudentRegistrationService));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ConfirmEmailAsync_ReturnsInvalidToken_ForNonPositiveUserId(long userId)
    {
        var result = await _service.ConfirmEmailAsync(userId, "token");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidToken", result.ErrorCode);
        await _userManager.DidNotReceive().FindByIdAsync(Arg.Any<string>());
        await _userManager.DidNotReceive().ConfirmEmailAsync(
            Arg.Any<IdentityUser<long>>(),
            Arg.Any<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ConfirmEmailAsync_ReturnsInvalidToken_ForBlankToken(string? token)
    {
        var result = await _service.ConfirmEmailAsync(UserId, token!);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidToken", result.ErrorCode);
        await _userManager.DidNotReceive().ConfirmEmailAsync(
            Arg.Any<IdentityUser<long>>(),
            Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReturnsInvalidToken_WhenUserUnknown()
    {
        _userManager.FindByIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.ConfirmEmailAsync(UserId, "token");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidToken", result.ErrorCode);
        await _userManager.DidNotReceive().ConfirmEmailAsync(
            Arg.Any<IdentityUser<long>>(),
            Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReturnsSuccess_WithoutConfirming_WhenAlreadyConfirmed()
    {
        _user.EmailConfirmed = true;

        var result = await _service.ConfirmEmailAsync(UserId, "token");

        Assert.True(result.Succeeded);
        await _userManager.DidNotReceive().ConfirmEmailAsync(
            Arg.Any<IdentityUser<long>>(),
            Arg.Any<string>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReturnsInvalidToken_WhenIdentityConfirmFails()
    {
        _userManager.ConfirmEmailAsync(Arg.Any<IdentityUser<long>>(), Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Failed(
                new IdentityError { Code = "InvalidToken", Description = "Invalid token." })));

        var result = await _service.ConfirmEmailAsync(UserId, "bad-token");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidToken", result.ErrorCode);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReturnsSuccess_AndConfirmsUser()
    {
        var result = await _service.ConfirmEmailAsync(UserId, " token ");

        Assert.True(result.Succeeded);
        await _userManager.Received(1).FindByIdAsync(UserId.ToString());
        await _userManager.Received(1).ConfirmEmailAsync(_user, " token ");
    }

    [Fact]
    public async Task DeleteIfUnconfirmedAsync_DelegatesToRepository()
    {
        await _service.DeleteIfUnconfirmedAsync(UserId);

        await _studentRepository.Received(1).DeleteIfUnconfirmedAsync(UserId);
    }

    private void RejectRegistration(string errorCode, string errorDescription) =>
        _studentRepository.AddAsync(Arg.Any<StudentDto>(), Arg.Any<string>())
            .Returns(Task.FromResult((
                Result: IdentityResult.Failed(new IdentityError
                {
                    Code = errorCode,
                    Description = errorDescription
                }),
                UserId: 0L,
                StudentId: 0L)));

    private List<Job> CapturedJobs() =>
        _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(call => (Job)call.GetArguments()[0]!)
            .ToList();

    private List<IState> CapturedStates() =>
        _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(call => (IState)call.GetArguments()[1]!)
            .ToList();

    private static bool IsConfirmationEmail(Job job) =>
        typeof(IEmailSender).IsAssignableFrom(job.Type) &&
        job.Method.Name == nameof(IEmailSender.SendAsync) &&
        job.Args.Count > 2 &&
        job.Args[2]?.ToString()?.Contains(ConfirmationLink, StringComparison.Ordinal) == true;
}
