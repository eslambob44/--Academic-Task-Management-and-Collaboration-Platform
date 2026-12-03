using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using DataAccess_Layer.Models;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsStudentRegistrationServiceTests
{
    private const long UserId = 7;

    private readonly IStudent _student;
    private readonly IDepartment _department;
    private readonly IEmailConfirmationService _confirmationService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly clsStudentRegistrationService _service;

    public clsStudentRegistrationServiceTests()
    {
        _student = Substitute.For<IStudent>();
        _student.UserId.Returns(UserId);
        _student.AddAsync(Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Success));

        _department = Substitute.For<IDepartment>();
        _department.findById(Arg.Any<long>())
            .Returns(Task.FromResult<DepartmentDto?>(new DepartmentDto { Id = 1, Name = "General" }));

        _confirmationService = Substitute.For<IEmailConfirmationService>();
        _confirmationService.SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(Task.FromResult(RegistrationResult.Success()));
        _confirmationService.ResendConfirmationAsync(Arg.Any<string>())
            .Returns(Task.FromResult(RegistrationResult.Success()));
        _confirmationService.ConfirmEmailAsync(Arg.Any<long>(), Arg.Any<string>())
            .Returns(Task.FromResult(RegistrationResult.Success()));

        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();

        var options = Substitute.For<IOptions<clsEmailConfirmationSettings>>();
        options.Value.Returns(new clsEmailConfirmationSettings
        {
            BaseUrl = "https://test.local",
            ConfirmPath = "/api/student/confirm-email",
            AccountLifetimeMinutes = 20
        });

        _service = new clsStudentRegistrationService(
            _student,
            _department,
            _confirmationService,
            _backgroundJobClient,
            options);
    }

    [Theory]
    [InlineData(null, "student@example.com", "P@ssw0rd123", "231600348")]
    [InlineData("", "student@example.com", "P@ssw0rd123", "231600348")]
    [InlineData("   ", "student@example.com", "P@ssw0rd123", "231600348")]
    [InlineData("StudentOne", null, "P@ssw0rd123", "231600348")]
    [InlineData("StudentOne", "", "P@ssw0rd123", "231600348")]
    [InlineData("StudentOne", "student@example.com", null, "231600348")]
    [InlineData("StudentOne", "student@example.com", "", "231600348")]
    [InlineData("StudentOne", "student@example.com", " ", "231600348")]
    [InlineData("StudentOne", "student@example.com", "P@ssw0rd123", null)]
    [InlineData("StudentOne", "student@example.com", "P@ssw0rd123", "")]
    [InlineData("StudentOne", "student@example.com", "P@ssw0rd123", " ")]
    public async Task RegisterAsync_ReturnsInvalidRequest_ForBlankFields(
        string? userName,
        string? email,
        string? password,
        string? studentCardId)
    {
        var result = await _service.RegisterAsync(userName!, email!, password!, studentCardId!, 1);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        _student.DidNotReceive().CopyFromDto(Arg.Any<StudentDto>());
        await _student.DidNotReceive().AddAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task RegisterAsync_ReturnsRegistrationFailed_WhenStudentCannotBeAdded()
    {
        _student.AddAsync("P@ssw0rd123")
            .Returns(Task.FromResult(IdentityResult.Failed(
                new IdentityError
                {
                    Code = "DuplicateEmail",
                    Description = "Email 'student@example.com' is already taken."
                })));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 1);

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Contains("already taken", result.Description);

        await _confirmationService.DidNotReceive().SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RegisterAsync_CopiesTrimmedDtoAndAddsStudent_OnSuccess()
    {
        var result = await _service.RegisterAsync(" StudentOne ", " student@example.com ", "P@ssw0rd123", "231600348", 1);

        Assert.True(result.Succeeded);

        _student.Received(1).CopyFromDto(Arg.Is<StudentDto>(
            dto => dto.Name == "StudentOne" && dto.Email == "student@example.com" && dto.StudentCardId == "231600348" && dto.DepartmentId == 1));
        await _student.Received(1).AddAsync("P@ssw0rd123");
        await _confirmationService.Received(1).SendConfirmationAsync(UserId, "/api/student/confirm-email", true);
    }

    [Fact]
    public async Task RegisterAsync_ReturnsConfirmationFailure_AndSchedulesNothing()
    {
        _confirmationService.SendConfirmationAsync(UserId, "/api/student/confirm-email", true)
            .Returns(Task.FromResult(RegistrationResult.Failed(
                "RegistrationFailed",
                "The account could not be created.")));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 1);

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Equal("The account could not be created.", result.Description);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RegisterAsync_SchedulesDeletionJob_WithConfiguredLifetime()
    {
        var before = DateTime.UtcNow;
        await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 1);
        var after = DateTime.UtcNow;

        var deletionJob = Assert.Single(CapturedJobs(), job => job.Type == typeof(IStudentRegistrationService));
        Assert.Equal(nameof(IStudentRegistrationService.DeleteIfUnconfirmedAsync), deletionJob.Method.Name);
        Assert.Equal(UserId, deletionJob.Args[0]);

        var scheduledState = Assert.IsType<ScheduledState>(CapturedStates().Single(state => state is ScheduledState));
        Assert.InRange(scheduledState.EnqueueAt, before.AddMinutes(20), after.AddMinutes(20));
    }

    [Fact]
    public async Task ResendConfirmationAsync_DelegatesToConfirmationService()
    {
        var result = await _service.ResendConfirmationAsync("student@example.com");

        Assert.True(result.Succeeded);
        await _confirmationService.Received(1).ResendConfirmationAsync("student@example.com");
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsConfirmationServiceFailure()
    {
        _confirmationService.ResendConfirmationAsync(Arg.Any<string>())
            .Returns(Task.FromResult(RegistrationResult.Failed("InvalidEmail", "Email is required.")));

        var result = await _service.ResendConfirmationAsync("");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidEmail", result.ErrorCode);
    }

    [Fact]
    public async Task ConfirmEmailAsync_DelegatesToConfirmationService()
    {
        var result = await _service.ConfirmEmailAsync(UserId, "token");

        Assert.True(result.Succeeded);
        await _confirmationService.Received(1).ConfirmEmailAsync(UserId, "token");
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReturnsConfirmationServiceFailure()
    {
        _confirmationService.ConfirmEmailAsync(Arg.Any<long>(), Arg.Any<string>())
            .Returns(Task.FromResult(RegistrationResult.Failed(
                "InvalidToken",
                "The confirmation link is invalid or has expired.")));

        var result = await _service.ConfirmEmailAsync(UserId, "bad-token");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidToken", result.ErrorCode);
    }

    [Fact]
    public async Task DeleteIfUnconfirmedAsync_DelegatesToStudent()
    {
        await _service.DeleteIfUnconfirmedAsync(UserId);

        await _student.Received(1).DeleteIfUnconfirmedAsync(UserId);
    }

    [Theory]
    [InlineData("12345678")]      // 8 digits
    [InlineData("1234567890")]    // 10 digits
    [InlineData("abcdefghi")]     // letters
    [InlineData("2316 0348")]     // space inside
    [InlineData("23160034a")]     // one letter
    public async Task RegisterAsync_ReturnsInvalidRequest_ForStudentCardIdNotExactlyNineDigits(
        string studentCardId)
    {
        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", studentCardId, 1);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        _student.DidNotReceive().CopyFromDto(Arg.Any<StudentDto>());
        await _student.DidNotReceive().AddAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task RegisterAsync_ReturnsStudentIdTaken_WhenStudentCardIdAlreadyExists()
    {
        _student.StudentCardIdExistsAsync("231600348")
            .Returns(Task.FromResult(true));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 1);

        Assert.False(result.Succeeded);
        Assert.Equal("StudentIdTaken", result.ErrorCode);

        _student.DidNotReceive().CopyFromDto(Arg.Any<StudentDto>());
        await _student.DidNotReceive().AddAsync(Arg.Any<string>());
        await _confirmationService.DidNotReceive().SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task RegisterAsync_Proceeds_WhenStudentCardIdIsUnique()
    {
        _student.StudentCardIdExistsAsync("231600348")
            .Returns(Task.FromResult(false));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 1);

        Assert.True(result.Succeeded);
        await _student.Received(1).StudentCardIdExistsAsync("231600348");
        await _student.Received(1).AddAsync("P@ssw0rd123");
    }

    [Fact]
    public async Task RegisterAsync_ReturnsInvalidRequest_WhenDepartmentIdIsZero()
    {
        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 0);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        _student.DidNotReceive().CopyFromDto(Arg.Any<StudentDto>());
        await _student.DidNotReceive().AddAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task RegisterAsync_ReturnsDepartmentNotFound_WhenDepartmentDoesNotExist()
    {
        _department.findById(99).Returns(Task.FromResult<DepartmentDto?>(null));

        var result = await _service.RegisterAsync("StudentOne", "student@example.com", "P@ssw0rd123", "231600348", 99);

        Assert.False(result.Succeeded);
        Assert.Equal("DepartmentNotFound", result.ErrorCode);
        _student.DidNotReceive().CopyFromDto(Arg.Any<StudentDto>());
        await _student.DidNotReceive().AddAsync(Arg.Any<string>());
    }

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
}
