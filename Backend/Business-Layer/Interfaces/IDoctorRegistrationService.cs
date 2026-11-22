using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IDoctorRegistrationService
{
    Task<RegistrationResult> AddDoctorAsync(
        long adminId,
        string userName,
        string email,
        string password,
        long departmentId);
    Task<RegistrationResult> ResendConfirmationAsync(long doctorId);
    Task SendConfirmationEmailAsync(long userId, string confirmPath, long adminId);
}
