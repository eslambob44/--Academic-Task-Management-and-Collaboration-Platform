using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Interfaces;

namespace Business_Layer.Services;

public class clsDoctorManagementService : IDoctorManagementService
{
    private readonly IDoctor _doctor;
    private readonly IDepartment _department;
    private readonly IDoctorRepository _doctorRepository;

    public clsDoctorManagementService(
        IDoctor doctor,
        IDepartment department,
        IDoctorRepository doctorRepository)
    {
        _doctor = doctor;
        _department = department;
        _doctorRepository = doctorRepository;
    }

    public async Task<OperationResult> UpdateAsync(long doctorId, string userName, string email, long departmentId)
    {
        if (doctorId <= 0 ||
            string.IsNullOrWhiteSpace(userName) ||
            string.IsNullOrWhiteSpace(email) ||
            departmentId <= 0)
        {
            return OperationResult.Failed(
                "InvalidRequest",
                "Doctor, user name, email and department are required.");
        }

        var doctor = await _doctor.findById(doctorId);
        if (doctor is null)
        {
            return OperationResult.Failed("DoctorNotFound", "The doctor could not be found.");
        }

        var department = await _department.findById(departmentId);
        if (department is null)
        {
            return OperationResult.Failed("DepartmentNotFound", "The department could not be found.");
        }

        var result = await _doctorRepository.UpdateAsync(
            doctorId,
            userName.Trim(),
            email.Trim(),
            department.Id);

        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            return OperationResult.Failed(
                error.Code,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        return OperationResult.Success();
    }

    public async Task<OperationResult> ChangeNameAsync(long doctorId, string userName)
    {
        if (doctorId <= 0 || string.IsNullOrWhiteSpace(userName))
        {
            return OperationResult.Failed("InvalidRequest", "Doctor and user name are required.");
        }

        var doctor = await _doctor.findById(doctorId);
        if (doctor is null)
        {
            return OperationResult.Failed("DoctorNotFound", "The doctor could not be found.");
        }

        var result = await _doctorRepository.ChangeUserNameAsync(doctorId, userName.Trim());
        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            return OperationResult.Failed(
                error.Code,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        return OperationResult.Success();
    }

    public async Task<OperationResult> ChangePasswordAsync(
        long doctorId,
        string currentPassword,
        string newPassword)
    {
        if (doctorId <= 0 ||
            string.IsNullOrWhiteSpace(currentPassword) ||
            string.IsNullOrWhiteSpace(newPassword))
        {
            return OperationResult.Failed(
                "InvalidRequest",
                "Doctor, current password and new password are required.");
        }

        var doctor = await _doctor.findById(doctorId);
        if (doctor is null)
        {
            return OperationResult.Failed("DoctorNotFound", "The doctor could not be found.");
        }

        var result = await _doctorRepository.ChangePasswordAsync(
            doctorId,
            currentPassword,
            newPassword);

        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            return OperationResult.Failed(
                error.Code,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        return OperationResult.Success();
    }

    public async Task<OperationResult> SoftDeleteAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return OperationResult.Failed("InvalidRequest", "Doctor is required.");
        }

        var doctor = await _doctor.findById(doctorId);
        if (doctor is null)
        {
            return OperationResult.Failed("DoctorNotFound", "The doctor could not be found.");
        }

        var deleted = await _doctorRepository.SoftDeleteAsync(doctorId);
        if (!deleted)
        {
            return OperationResult.Failed("DoctorNotFound", "The doctor could not be found.");
        }

        return OperationResult.Success();
    }
}
