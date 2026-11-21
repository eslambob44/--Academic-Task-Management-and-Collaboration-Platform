using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IEmailConfirmationService
{
    Task<RegistrationResult> SendConfirmationAsync(long userId);
    Task<RegistrationResult> ResendConfirmationAsync(string email);
    Task<RegistrationResult> ConfirmEmailAsync(long userId, string token);
}
