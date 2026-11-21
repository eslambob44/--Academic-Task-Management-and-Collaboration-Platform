using Business_Layer.Interfaces;
using Business_Layer.Options;
using Business_Layer.Services;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Hangfire;
using Hangfire.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsPasswordResetServiceTests
{
    private const string HmacKey = "test-hmac-key";
    private const string Email = "student@example.com";
    private const string ResetToken = "reset-token";
    private const string NewPassword = "NewP@ssw0rd123";
    private const string ConfirmationLink = "https://test.local/api/student/confirm-email?userId=7&token=abc";

    private readonly clsPasswordResetSettings _settings;
    private readonly IPasswordResetRepository _resetRepository;
    private readonly UserManager<IdentityUser<long>> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IEmailConfirmationLinkFactory _linkFactory;
    private readonly IdentityUser<long> _user;
    private readonly clsPasswordResetService _service;

    public clsPasswordResetServiceTests()
    {
        _settings = new clsPasswordResetSettings
        {
            CodeLifetimeMinutes = 3,
            ResendCooldownSeconds = 60,
            MaxAttempts = 5,
            CodeMin = 100000,
            CodeMax = 1000000,
            HmacKey = HmacKey
        };

        _resetRepository = Substitute.For<IPasswordResetRepository>();
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(null));
        _resetRepository.AddAsync(Arg.Any<PasswordResetCode>())
            .Returns(Task.CompletedTask);
        _resetRepository.UpdateAsync(Arg.Any<PasswordResetCode>())
            .Returns(Task.CompletedTask);
        _resetRepository.DeleteAsync(Arg.Any<PasswordResetCode>())
            .Returns(Task.CompletedTask);
        _resetRepository.DeleteExpiredAsync(Arg.Any<string>())
            .Returns(Task.CompletedTask);

        _user = new IdentityUser<long>
        {
            Id = 7,
            UserName = "StudentOne",
            Email = Email,
            EmailConfirmed = true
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

        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(_user));
        _userManager.GeneratePasswordResetTokenAsync(Arg.Any<IdentityUser<long>>())
            .Returns(Task.FromResult(ResetToken));
        _userManager.ResetPasswordAsync(
                Arg.Any<IdentityUser<long>>(),
                Arg.Any<string>(),
                Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Success));

        _emailSender = Substitute.For<IEmailSender>();
        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();

        _linkFactory = Substitute.For<IEmailConfirmationLinkFactory>();
        _linkFactory.CreateLinkAsync(Arg.Any<IdentityUser<long>>())
            .Returns(Task.FromResult(ConfirmationLink));

        _service = new clsPasswordResetService(
            _resetRepository,
            _userManager,
            _emailSender,
            _backgroundJobClient,
            _linkFactory,
            CreateOptions(_settings));
    }

    [Fact]
    public void Constructor_Throws_WhenHmacKeyIsEmpty()
    {
        var settings = new clsPasswordResetSettings { HmacKey = "   " };

        Assert.Throws<InvalidOperationException>(() => new clsPasswordResetService(
            _resetRepository,
            _userManager,
            _emailSender,
            _backgroundJobClient,
            _linkFactory,
            CreateOptions(settings)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RequestPasswordResetAsync_ReturnsInvalidEmail_ForBlankEmail(string? email)
    {
        var result = await _service.RequestPasswordResetAsync(email!);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidEmail", result.ErrorCode);
        await _userManager.DidNotReceive().FindByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task RequestPasswordResetAsync_ReturnsSuccess_AndSendsNothing_WhenUserUnknown()
    {
        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.RequestPasswordResetAsync("unknown@example.com");

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);
        await _resetRepository.DidNotReceive().AddAsync(Arg.Any<PasswordResetCode>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RequestPasswordResetAsync_SendsConfirmationLink_WhenUserNotConfirmed()
    {
        _user.EmailConfirmed = false;

        var result = await _service.RequestPasswordResetAsync(Email);

        Assert.True(result.Succeeded);
        await _linkFactory.Received(1).CreateLinkAsync(_user);
        await _resetRepository.DidNotReceive().AddAsync(Arg.Any<PasswordResetCode>());

        var emailJob = Assert.Single(CapturedJobs());
        Assert.Equal("Confirm your email address", emailJob.Args[1]);
        Assert.Contains(ConfirmationLink, emailJob.Args[2]!.ToString()!);
    }

    [Fact]
    public async Task RequestPasswordResetAsync_ReturnsCooldownActive_WhenRecentCodeExists()
    {
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(new PasswordResetCode
            {
                Email = Email,
                CodeHash = "any-hash",
                GeneratedAt = DateTime.UtcNow.AddSeconds(-10),
                ExpiresAt = DateTime.UtcNow.AddMinutes(2),
                FailedAttempts = 0
            }));

        var result = await _service.RequestPasswordResetAsync(Email);

        Assert.False(result.Succeeded);
        Assert.Equal("CooldownActive", result.ErrorCode);
        await _resetRepository.DidNotReceive().AddAsync(Arg.Any<PasswordResetCode>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RequestPasswordResetAsync_IssuesNewCode_AfterCooldown()
    {
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(new PasswordResetCode
            {
                Email = Email,
                CodeHash = "any-hash",
                GeneratedAt = DateTime.UtcNow.AddSeconds(-61),
                ExpiresAt = DateTime.UtcNow.AddMinutes(2),
                FailedAttempts = 0
            }));

        var result = await _service.RequestPasswordResetAsync(Email);

        Assert.True(result.Succeeded);
        await _resetRepository.Received(1).AddAsync(Arg.Any<PasswordResetCode>());
        Assert.Single(CapturedJobs());
    }

    [Fact]
    public async Task RequestPasswordResetAsync_DeletesExpiredCodes_ForConfirmedUser()
    {
        var result = await _service.RequestPasswordResetAsync(" Student@Example.COM ");

        Assert.True(result.Succeeded);
        await _userManager.Received(1).FindByEmailAsync(Email);
        await _resetRepository.Received(1).DeleteExpiredAsync(Email);
        await _resetRepository.Received(1).AddAsync(
            Arg.Is<PasswordResetCode>(code => code.Email == Email));
    }

    [Fact]
    public async Task RequestPasswordResetAsync_StoresHashedCodeAndEmailsThePlainCode()
    {
        var before = DateTime.UtcNow;
        await _service.RequestPasswordResetAsync(Email);
        var after = DateTime.UtcNow;

        var storedCode = StoredCode();
        var emailedCode = EmailedCode();

        Assert.Equal(Email, storedCode.Email);
        Assert.Equal(0, storedCode.FailedAttempts);
        Assert.NotEqual(emailedCode, storedCode.CodeHash);
        Assert.Equal(clsHashUtility.ComputeHmacSha256Hash(emailedCode, HmacKey), storedCode.CodeHash);
        Assert.InRange(storedCode.GeneratedAt, before, after);
        Assert.InRange(storedCode.ExpiresAt, before.AddMinutes(3), after.AddMinutes(3));
    }

    [Fact]
    public async Task RequestPasswordResetAsync_GeneratesSixDigitCode_InConfiguredRange()
    {
        await _service.RequestPasswordResetAsync(Email);

        var emailedCode = EmailedCode();

        Assert.Matches(@"^\d{6}$", emailedCode);
        Assert.InRange(int.Parse(emailedCode), _settings.CodeMin, _settings.CodeMax - 1);
    }

    [Theory]
    [InlineData(null, "123456")]
    [InlineData("", "123456")]
    [InlineData("   ", "123456")]
    [InlineData(Email, null)]
    [InlineData(Email, "")]
    [InlineData(Email, "   ")]
    public async Task ResetPasswordAsync_ReturnsInvalidCode_WhenEmailOrCodeIsBlank(
        string? email,
        string? code)
    {
        var result = await _service.ResetPasswordAsync(email!, code!, NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidCode", result.ErrorCode);
        await _userManager.DidNotReceive().FindByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsInvalidCode_WhenUserUnknown()
    {
        _userManager.FindByEmailAsync(Arg.Any<string>())
            .Returns(Task.FromResult<IdentityUser<long>?>(null));

        var result = await _service.ResetPasswordAsync("unknown@example.com", "123456", NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidCode", result.ErrorCode);
        await _resetRepository.DidNotReceive().GetLatestActiveAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsInvalidCode_WhenUserNotConfirmed()
    {
        _user.EmailConfirmed = false;

        var result = await _service.ResetPasswordAsync(Email, "123456", NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidCode", result.ErrorCode);
        await _resetRepository.DidNotReceive().GetLatestActiveAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsInvalidCode_WhenNoActiveCode()
    {
        var result = await _service.ResetPasswordAsync(Email, "123456", NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidCode", result.ErrorCode);
        await _userManager.DidNotReceive().GeneratePasswordResetTokenAsync(Arg.Any<IdentityUser<long>>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsTooManyAttempts_WhenLimitReached()
    {
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(ActiveCode(Hash("123456"), failedAttempts: 5)));

        var result = await _service.ResetPasswordAsync(Email, "123456", NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("TooManyAttempts", result.ErrorCode);
        await _resetRepository.DidNotReceive().UpdateAsync(Arg.Any<PasswordResetCode>());
        await _userManager.DidNotReceive().GeneratePasswordResetTokenAsync(Arg.Any<IdentityUser<long>>());
    }

    [Fact]
    public async Task ResetPasswordAsync_IncrementsFailedAttempts_ForWrongCode()
    {
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(ActiveCode(Hash("123456"))));

        var result = await _service.ResetPasswordAsync(Email, "654321", NewPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidCode", result.ErrorCode);

        var updated = UpdatedCode();
        Assert.Equal(1, updated.FailedAttempts);
        await _userManager.DidNotReceive().ResetPasswordAsync(
            Arg.Any<IdentityUser<long>>(),
            Arg.Any<string>(),
            Arg.Any<string>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ResetsPassword_AndDeletesCode_ForCorrectCode()
    {
        var activeCode = ActiveCode(Hash("123456"));
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(activeCode));

        var result = await _service.ResetPasswordAsync(" Student@Example.COM ", "123456", NewPassword);

        Assert.True(result.Succeeded);
        await _userManager.Received(1).FindByEmailAsync(Email);
        await _userManager.Received(1).GeneratePasswordResetTokenAsync(_user);
        await _userManager.Received(1).ResetPasswordAsync(_user, ResetToken, NewPassword);
        await _resetRepository.Received(1).DeleteAsync(activeCode);
        await _resetRepository.DidNotReceive().UpdateAsync(Arg.Any<PasswordResetCode>());
    }

    [Fact]
    public async Task ResetPasswordAsync_ResetsPassword_WhenCodeHasSurroundingWhitespace()
    {
        var activeCode = ActiveCode(Hash("123456"));
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(activeCode));

        var result = await _service.ResetPasswordAsync(Email, "  123456  ", NewPassword);

        Assert.True(result.Succeeded);
        await _userManager.Received(1).ResetPasswordAsync(_user, ResetToken, NewPassword);
        await _resetRepository.Received(1).DeleteAsync(activeCode);
    }

    [Fact]
    public async Task ResetPasswordAsync_ReturnsPasswordPolicyFailed_AndKeepsCode_WhenIdentityRejectsPassword()
    {
        _resetRepository.GetLatestActiveAsync(Arg.Any<string>())
            .Returns(Task.FromResult<PasswordResetCode?>(ActiveCode(Hash("123456"))));
        _userManager.ResetPasswordAsync(
                Arg.Any<IdentityUser<long>>(),
                Arg.Any<string>(),
                Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordTooShort",
                Description = "Passwords must be at least 10 characters."
            })));

        var result = await _service.ResetPasswordAsync(Email, "123456", "short");

        Assert.False(result.Succeeded);
        Assert.Equal("PasswordPolicyFailed", result.ErrorCode);
        Assert.Contains("Passwords must be at least 10 characters.", result.Description);
        await _resetRepository.DidNotReceive().DeleteAsync(Arg.Any<PasswordResetCode>());
        await _resetRepository.DidNotReceive().UpdateAsync(Arg.Any<PasswordResetCode>());
    }

    private static IOptions<clsPasswordResetSettings> CreateOptions(clsPasswordResetSettings settings)
    {
        var options = Substitute.For<IOptions<clsPasswordResetSettings>>();
        options.Value.Returns(settings);
        return options;
    }

    private static string Hash(string code) => clsHashUtility.ComputeHmacSha256Hash(code, HmacKey);

    private static PasswordResetCode ActiveCode(string codeHash, int failedAttempts = 0) =>
        new()
        {
            Email = Email,
            CodeHash = codeHash,
            GeneratedAt = DateTime.UtcNow.AddSeconds(-120),
            ExpiresAt = DateTime.UtcNow.AddMinutes(1),
            FailedAttempts = failedAttempts
        };

    private List<Job> CapturedJobs() =>
        _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(call => (Job)call.GetArguments()[0]!)
            .ToList();

    private PasswordResetCode StoredCode() =>
        _resetRepository.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IPasswordResetRepository.AddAsync))
            .Select(call => (PasswordResetCode)call.GetArguments()[0]!)
            .Single();

    private PasswordResetCode UpdatedCode() =>
        _resetRepository.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IPasswordResetRepository.UpdateAsync))
            .Select(call => (PasswordResetCode)call.GetArguments()[0]!)
            .Single();

    private string EmailedCode()
    {
        const string marker = "Your password reset code is:";

        var emailJob = Assert.Single(CapturedJobs(), job => typeof(IEmailSender).IsAssignableFrom(job.Type));
        var body = emailJob.Args[2]!.ToString()!;
        var markerIndex = body.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(markerIndex >= 0, "The reset email does not contain the code marker.");

        return body[(markerIndex + marker.Length)..].Trim();
    }
}
