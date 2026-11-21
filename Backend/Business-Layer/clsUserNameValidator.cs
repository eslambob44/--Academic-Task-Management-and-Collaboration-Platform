using Microsoft.AspNetCore.Identity;

namespace Business_Layer;

public class clsUserNameValidator : IUserValidator<IdentityUser<long>>
{
    public Task<IdentityResult> ValidateAsync(UserManager<IdentityUser<long>> manager, IdentityUser<long> user)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(user);

        var userName = user.UserName;

        if (string.IsNullOrWhiteSpace(userName))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "UserNameRequired",
                Description = "User name is required."
            }));
        }

        if (!userName.Any(char.IsUpper) || !userName.Any(char.IsLower))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "UserNameRequiresCasing",
                Description = "User name must contain at least one uppercase and one lowercase letter."
            }));
        }

        return Task.FromResult(IdentityResult.Success);
    }
}
