using DataAccess_Layer.Constants;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Services;

public static class clsRoleSeeder
{
    public static async Task SeedAsync(RoleManager<IdentityRole<long>> roleManager)
    {
        ArgumentNullException.ThrowIfNull(roleManager);

        foreach (var roleName in clsSystemRoles.All)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            await roleManager.CreateAsync(new IdentityRole<long>(roleName));
        }
    }
}
