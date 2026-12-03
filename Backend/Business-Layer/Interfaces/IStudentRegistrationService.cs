using Business_Layer.Models;

namespace Business_Layer.Interfaces
{
    public interface IStudentRegistrationService
    {
        Task<RegistrationResult> RegisterAsync(string userName, string email, string password, string studentCardId, long departmentId);
        Task<RegistrationResult> ResendConfirmationAsync(string email);
        Task<RegistrationResult> ConfirmEmailAsync(long userId, string token);
        Task DeleteIfUnconfirmedAsync(long userId);
    }
}
