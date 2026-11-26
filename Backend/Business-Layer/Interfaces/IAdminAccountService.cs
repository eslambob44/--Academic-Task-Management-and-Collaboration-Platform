using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IAdminAccountService
{
    Task<OperationResult> ChangePasswordAsync(long userId, string currentPassword, string newPassword);
}
