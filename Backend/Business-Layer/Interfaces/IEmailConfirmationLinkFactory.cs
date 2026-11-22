using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces
{
    public interface IEmailConfirmationLinkFactory
    {
        Task<string> CreateLinkAsync(IdentityUser<long> user);
        Task<string> CreateLinkAsync(IdentityUser<long> user, string confirmPath);
    }
}
