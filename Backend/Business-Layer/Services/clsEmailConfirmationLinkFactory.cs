using Business_Layer.Interfaces;
using Business_Layer.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsEmailConfirmationLinkFactory : IEmailConfirmationLinkFactory
    {
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly clsEmailConfirmationSettings _settings;

        public clsEmailConfirmationLinkFactory(
            UserManager<IdentityUser<long>> userManager,
            IOptions<clsEmailConfirmationSettings> settings)
        {
            _userManager = userManager;
            _settings = settings.Value;

            if (string.IsNullOrWhiteSpace(_settings.BaseUrl))
            {
                throw new InvalidOperationException("EmailConfirmation:BaseUrl is not configured.");
            }
        }

        public async Task<string> CreateLinkAsync(IdentityUser<long> user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);

            return $"{_settings.BaseUrl.TrimEnd('/')}{_settings.ConfirmPath}" +
                   $"?userId={user.Id}&token={Uri.EscapeDataString(token)}";
        }
    }
}
