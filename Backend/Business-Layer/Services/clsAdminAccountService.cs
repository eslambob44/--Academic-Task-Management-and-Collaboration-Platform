using Business_Layer.Interfaces;
using Business_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Services;

public class clsAdminAccountService : IAdminAccountService
{
    private readonly UserManager<IdentityUser<long>> _userManager;

    public clsAdminAccountService(UserManager<IdentityUser<long>> userManager)
    {
        _userManager = userManager;
    }

    public async Task<OperationResult> ChangePasswordAsync(
        long userId,
        string currentPassword,
        string newPassword)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(currentPassword) || string.IsNullOrWhiteSpace(newPassword))
        {
            return OperationResult.Failed(
                "InvalidRequest",
                "Current password and new password are required.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return OperationResult.Failed("UserNotFound", "No user is linked to this admin.");
        }

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            var error = result.Errors.First();
            return OperationResult.Failed(
                error.Code,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        return OperationResult.Success();
    }
}
