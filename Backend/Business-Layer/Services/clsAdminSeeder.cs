using Business_Layer.Options;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services;

public static class clsAdminSeeder
{
    public static async Task SeedAsync(clsAdmin admin, IOptions<clsAdminSeedSettings> settings)
    {
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(settings);

        var email = string.IsNullOrWhiteSpace(settings.Value.AdminEmail)
            ? null
            : settings.Value.AdminEmail;

        var found = await admin.findByName("Admin");

        if (found is null)
        {
            admin.CopyFromDto(new AdminDto
            {
                Name = "Admin",
                Email = email ?? string.Empty
            });

            await admin.AddAsync("Admin_1234");
            return;
        }

        if (email is not null && !string.Equals(found.Email, email, StringComparison.Ordinal))
        {
            await admin.ChangeEmail(found.UserId, email);
        }
    }
}
