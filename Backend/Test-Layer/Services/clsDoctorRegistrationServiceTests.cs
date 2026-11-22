using System.Threading;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using DataAccess_Layer.Models;
using Hangfire;
using Hangfire.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsDoctorRegistrationServiceTests
{
    private const long AdminId = 5;
    private const long UserId = 90;
    private const string DoctorConfirmPath = "/api/doctor/confirm-email";
    private const string AdminEmail = "admin@example.com";
    private const string DoctorEmail = "doctor@example.com";

    private readonly IDoctor _doctor;
    private readonly IAdmin _admin;
    private readonly IDepartment _department;
    private readonly IEmailConfirmationService _confirmationService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IEmailSender _emailSender;
    private readonly clsDoctorRegistrationService _service;

    public clsDoctorRegistrationServiceTests()
    {
        _doctor = Substitute.For<IDoctor>();
        _doctor.UserId.Returns(UserId);
        _doctor.AddAsync(Arg.Any<string>())
            .Returns(Task.FromResult(IdentityResult.Success));
        _doctor.findByUserId(Arg.Any<long>())
            .Returns(Task.FromResult<DoctorResponseDTO?>(new DoctorResponseDTO
            {
                Id = 42,
                UserId = UserId,
                AdminId = AdminId,
                Email = DoctorEmail
            }));

        _admin = Substitute.For<IAdmin>();
        _admin.findById(Arg.Any<long>())
            .Returns(Task.FromResult<AdminDto?>(new AdminDto
            {
                Id = AdminId,
                UserId = 1,
                Email = AdminEmail
            }));

        _department = Substitute.For<IDepartment>();
        _department.findById(Arg.Any<long>())
            .Returns(Task.FromResult<DepartmentDto?>(new DepartmentDto
            {
                Id = 3,
                Name = "Electrical Power"
            }));

        _confirmationService = Substitute.For<IEmailConfirmationService>();
        _confirmationService.SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(Task.FromResult(RegistrationResult.Success()));

        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();
        _emailSender = Substitute.For<IEmailSender>();

        var options = Substitute.For<IOptions<clsEmailConfirmationSettings>>();
        options.Value.Returns(new clsEmailConfirmationSettings
        {
            BaseUrl = "https://test.local",
            ConfirmPath = "/api/student/confirm-email",
            DoctorConfirmPath = DoctorConfirmPath
        });

        _service = new clsDoctorRegistrationService(
            _doctor,
            _admin,
            _department,
            _confirmationService,
            _backgroundJobClient,
            _emailSender,
            options);
    }

    [Fact]
    public void Constructor_Throws_WhenDoctorConfirmPathIsBlank()
    {
        var options = Substitute.For<IOptions<clsEmailConfirmationSettings>>();
        options.Value.Returns(new clsEmailConfirmationSettings { DoctorConfirmPath = "" });

        Assert.Throws<InvalidOperationException>(() =>
            new clsDoctorRegistrationService(
                _doctor,
                _admin,
                _department,
                _confirmationService,
                _backgroundJobClient,
                _emailSender,
                options));
    }

    [Theory]
    [InlineData(0, "DoctorOne", "doctor@example.com", "P@ssw0rd123", 3)]
    [InlineData(AdminId, null, "doctor@example.com", "P@ssw0rd123", 3)]
    [InlineData(AdminId, "DoctorOne", "", "P@ssw0rd123", 3)]
    [InlineData(AdminId, "DoctorOne", "doctor@example.com", null, 3)]
    [InlineData(AdminId, "DoctorOne", "doctor@example.com", "P@ssw0rd123", 0)]
    public async Task AddDoctorAsync_ReturnsInvalidRequest_ForBlankFields(
        long adminId,
        string? userName,
        string? email,
        string? password,
        long departmentId)
    {
        var result = await _service.AddDoctorAsync(adminId, userName!, email!, password!, departmentId);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _admin.DidNotReceive().findById(Arg.Any<long>());
        await _doctor.DidNotReceive().AddAsync(Arg.Any<string>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task AddDoctorAsync_ReturnsAdminNotFound_WhenAdminDoesNotExist()
    {
        _admin.findById(Arg.Any<long>())
            .Returns(Task.FromResult<AdminDto?>(null));

        var result = await _service.AddDoctorAsync(AdminId, "DoctorOne", "doctor@example.com", "P@ssw0rd123", 3);

        Assert.False(result.Succeeded);
        Assert.Equal("AdminNotFound", result.ErrorCode);
        await _doctor.DidNotReceive().AddAsync(Arg.Any<string>());
        await _department.DidNotReceive().findById(Arg.Any<long>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task AddDoctorAsync_ReturnsDepartmentNotFound_WhenDepartmentDoesNotExist()
    {
        _department.findById(Arg.Any<long>())
            .Returns(Task.FromResult<DepartmentDto?>(null));

        var result = await _service.AddDoctorAsync(
            AdminId, "DoctorOne", "doctor@example.com", "P@ssw0rd123", 999);

        Assert.False(result.Succeeded);
        Assert.Equal("DepartmentNotFound", result.ErrorCode);
        await _department.Received(1).findById(999);
        _doctor.DidNotReceive().CopyFromDto(Arg.Any<DoctorDto>());
        await _doctor.DidNotReceive().AddAsync(Arg.Any<string>());
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task AddDoctorAsync_ReturnsRegistrationFailed_WhenDoctorCannotBeAdded()
    {
        _doctor.AddAsync("P@ssw0rd123")
            .Returns(Task.FromResult(IdentityResult.Failed(
                new IdentityError { Code = "DuplicateEmail", Description = "Email is already taken." })));

        var result = await _service.AddDoctorAsync(AdminId, "DoctorOne", "doctor@example.com", "P@ssw0rd123", 3);

        Assert.False(result.Succeeded);
        Assert.Equal("RegistrationFailed", result.ErrorCode);
        Assert.Contains("already taken", result.Description);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task AddDoctorAsync_CopiesDoctorAndEnqueuesConfirmation()
    {
        var result = await _service.AddDoctorAsync(AdminId, " DoctorOne ", " doctor@example.com ", "P@ssw0rd123", 3);

        Assert.True(result.Succeeded);
        await _admin.Received(1).findById(AdminId);
        await _department.Received(1).findById(3);
        _doctor.Received(1).CopyFromDto(Arg.Is<DoctorDto>(dto =>
            dto.AdminId == AdminId &&
            dto.DepartmentId == 3 &&
            dto.Name == "DoctorOne" &&
            dto.Email == "doctor@example.com"));
        await _doctor.Received(1).AddAsync("P@ssw0rd123");

        var job = Assert.Single(CapturedJobs(), IsSendConfirmationJob);
        Assert.Equal(UserId, job.Args[0]);
        Assert.Equal(DoctorConfirmPath, job.Args[1]);
        Assert.Equal(AdminId, job.Args[2]);

        await _confirmationService.DidNotReceive()
            .SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsDoctorNotFound_WhenDoctorDoesNotExist()
    {
        var result = await _service.ResendConfirmationAsync(42);

        Assert.False(result.Succeeded);
        Assert.Equal("DoctorNotFound", result.ErrorCode);
        await _doctor.Received(1).findById(42);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsEmailAlreadyConfirmed_WhenDoctorIsConfirmed()
    {
        _doctor.findById(42).Returns(Task.FromResult<DoctorResponseDTO?>(new DoctorResponseDTO
        {
            Id = 42,
            UserId = UserId,
            AdminId = AdminId,
            Email = DoctorEmail,
            EmailConfirmed = true
        }));

        var result = await _service.ResendConfirmationAsync(42);

        Assert.False(result.Succeeded);
        Assert.Equal("EmailAlreadyConfirmed", result.ErrorCode);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ReturnsDoctorEmailMissing_WhenDoctorHasNoEmail()
    {
        _doctor.findById(42).Returns(Task.FromResult<DoctorResponseDTO?>(new DoctorResponseDTO
        {
            Id = 42,
            UserId = UserId,
            AdminId = AdminId,
            Email = string.Empty
        }));

        var result = await _service.ResendConfirmationAsync(42);

        Assert.False(result.Succeeded);
        Assert.Equal("DoctorEmailMissing", result.ErrorCode);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task ResendConfirmationAsync_EnqueuesDoctorConfirmationJob()
    {
        _doctor.findById(42).Returns(Task.FromResult<DoctorResponseDTO?>(new DoctorResponseDTO
        {
            Id = 42,
            UserId = UserId,
            AdminId = AdminId,
            Email = DoctorEmail
        }));

        var result = await _service.ResendConfirmationAsync(42);

        Assert.True(result.Succeeded);
        var job = Assert.Single(CapturedJobs(), IsSendConfirmationJob);
        Assert.Equal(UserId, job.Args[0]);
        Assert.Equal(DoctorConfirmPath, job.Args[1]);
        Assert.Equal(AdminId, job.Args[2]);
    }

    [Fact]
    public async Task SendConfirmationEmailAsync_StopsAfterFirstSuccess()
    {
        await _service.SendConfirmationEmailAsync(UserId, DoctorConfirmPath, AdminId);

        await _confirmationService.Received(1).SendConfirmationAsync(UserId, DoctorConfirmPath, false);
        await _emailSender.DidNotReceive().SendAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendConfirmationEmailAsync_SendsAdminEmail_AfterFiveFailures()
    {
        _confirmationService.SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(Task.FromResult(RegistrationResult.Failed(
                "RegistrationFailed",
                "The account could not be created.")));

        await _service.SendConfirmationEmailAsync(UserId, DoctorConfirmPath, AdminId);

        await _confirmationService.Received(5).SendConfirmationAsync(UserId, DoctorConfirmPath, false);
        await _admin.Received(1).findById(AdminId);
        await _doctor.Received(1).findByUserId(UserId);
        await _emailSender.Received(1).SendAsync(
            AdminEmail,
            "Doctor confirmation email could not be sent",
            Arg.Is<string>(body =>
                body.Contains(DoctorEmail) &&
                body.Contains("5 attempts")),
            CancellationToken.None);
    }

    [Fact]
    public async Task SendConfirmationEmailAsync_DoesNotNotify_WhenAdminIsMissing()
    {
        _confirmationService.SendConfirmationAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<bool>())
            .Returns(Task.FromResult(RegistrationResult.Failed(
                "RegistrationFailed",
                "The account could not be created.")));
        _admin.findById(Arg.Any<long>())
            .Returns(Task.FromResult<AdminDto?>(null));

        await _service.SendConfirmationEmailAsync(UserId, DoctorConfirmPath, AdminId);

        await _confirmationService.Received(5).SendConfirmationAsync(UserId, DoctorConfirmPath, false);
        await _doctor.DidNotReceive().findByUserId(Arg.Any<long>());
        await _emailSender.DidNotReceive().SendAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    private List<Job> CapturedJobs() =>
        _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(call => (Job)call.GetArguments()[0]!)
            .ToList();

    private static bool IsSendConfirmationJob(Job job) =>
        typeof(IDoctorRegistrationService).IsAssignableFrom(job.Type) &&
        job.Method.Name == nameof(IDoctorRegistrationService.SendConfirmationEmailAsync);
}
