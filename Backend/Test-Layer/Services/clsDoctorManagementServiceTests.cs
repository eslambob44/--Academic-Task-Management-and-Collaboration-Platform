using Business_Layer.Interfaces;
using Business_Layer.Services;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsDoctorManagementServiceTests
{
    private readonly IDoctor _doctor;
    private readonly IDepartment _department;
    private readonly IDoctorRepository _doctorRepository;
    private readonly clsDoctorManagementService _service;

    public clsDoctorManagementServiceTests()
    {
        _doctor = Substitute.For<IDoctor>();
        _department = Substitute.For<IDepartment>();
        _doctorRepository = Substitute.For<IDoctorRepository>();
        _service = new clsDoctorManagementService(_doctor, _department, _doctorRepository);
    }

    private static DoctorResponseDTO CreateDoctor() => new()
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

    private static IdentityResult Failure(string code, string description) =>
        IdentityResult.Failed(new IdentityError { Code = code, Description = description });

    // ---------- ChangeNameAsync ----------

    [Theory]
    [InlineData(0, "New Name")]
    [InlineData(9, "")]
    [InlineData(9, "   ")]
    public async Task ChangeNameAsync_ReturnsInvalidRequest_WhenInputIsInvalid(long doctorId, string userName)
    {
        var result = await _service.ChangeNameAsync(doctorId, userName);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _doctorRepository.DidNotReceive()
            .ChangeUserNameAsync(Arg.Any<long>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangeNameAsync_ReturnsDoctorNotFound_WhenDoctorIsMissing()
    {
        _doctor.findById(99).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var result = await _service.ChangeNameAsync(99, "New Name");

        Assert.False(result.Succeeded);
        Assert.Equal("DoctorNotFound", result.ErrorCode);
        await _doctorRepository.DidNotReceive()
            .ChangeUserNameAsync(Arg.Any<long>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangeNameAsync_SurfacesRepositoryError_WhenIdentityFails()
    {
        _doctor.findById(9).Returns(Task.FromResult<DoctorResponseDTO?>(CreateDoctor()));
        _doctorRepository.ChangeUserNameAsync(9, "Taken Name")
            .Returns(Task.FromResult(Failure("DuplicateUserName", "User name 'Taken Name' is already taken.")));

        var result = await _service.ChangeNameAsync(9, "Taken Name");

        Assert.False(result.Succeeded);
        Assert.Equal("DuplicateUserName", result.ErrorCode);
        Assert.Contains("already taken", result.Description);
    }

    [Fact]
    public async Task ChangeNameAsync_Succeeds_AndPassesTrimmedName()
    {
        _doctor.findById(9).Returns(Task.FromResult<DoctorResponseDTO?>(CreateDoctor()));
        _doctorRepository.ChangeUserNameAsync(9, "New Name")
            .Returns(Task.FromResult(IdentityResult.Success));

        var result = await _service.ChangeNameAsync(9, "  New Name  ");

        Assert.True(result.Succeeded);
        await _doctorRepository.Received(1).ChangeUserNameAsync(9, "New Name");
    }

    // ---------- ChangePasswordAsync ----------

    [Theory]
    [InlineData(0, "OldPass1!", "NewPass1!")]
    [InlineData(9, "", "NewPass1!")]
    [InlineData(9, "OldPass1!", "")]
    public async Task ChangePasswordAsync_ReturnsInvalidRequest_WhenInputIsInvalid(
        long doctorId,
        string currentPassword,
        string newPassword)
    {
        var result = await _service.ChangePasswordAsync(doctorId, currentPassword, newPassword);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _doctorRepository.DidNotReceive()
            .ChangePasswordAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangePasswordAsync_ReturnsDoctorNotFound_WhenDoctorIsMissing()
    {
        _doctor.findById(99).Returns(Task.FromResult<DoctorResponseDTO?>(null));

        var result = await _service.ChangePasswordAsync(99, "OldPass1!", "NewPass1!");

        Assert.False(result.Succeeded);
        Assert.Equal("DoctorNotFound", result.ErrorCode);
        await _doctorRepository.DidNotReceive()
            .ChangePasswordAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task ChangePasswordAsync_SurfacesError_WhenCurrentPasswordIsWrong()
    {
        _doctor.findById(9).Returns(Task.FromResult<DoctorResponseDTO?>(CreateDoctor()));
        _doctorRepository.ChangePasswordAsync(9, "WrongPass1!", "NewPass1!")
            .Returns(Task.FromResult(Failure("PasswordMismatch", "Incorrect password.")));

        var result = await _service.ChangePasswordAsync(9, "WrongPass1!", "NewPass1!");

        Assert.False(result.Succeeded);
        Assert.Equal("PasswordMismatch", result.ErrorCode);
        Assert.Contains("Incorrect password", result.Description);
    }

    [Fact]
    public async Task ChangePasswordAsync_Succeeds_AndPassesBothPasswords()
    {
        _doctor.findById(9).Returns(Task.FromResult<DoctorResponseDTO?>(CreateDoctor()));
        _doctorRepository.ChangePasswordAsync(9, "OldPass1!", "NewPass1!")
            .Returns(Task.FromResult(IdentityResult.Success));

        var result = await _service.ChangePasswordAsync(9, "OldPass1!", "NewPass1!");

        Assert.True(result.Succeeded);
        await _doctorRepository.Received(1).ChangePasswordAsync(9, "OldPass1!", "NewPass1!");
    }
}