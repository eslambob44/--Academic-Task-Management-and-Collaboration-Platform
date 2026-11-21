using System;
using System.Linq;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsStudentRegistrationService : IStudentRegistrationService
    {
        private readonly IStudentRepository _studentRepository;
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly IEmailConfirmationLinkFactory _linkFactory;
        private readonly clsEmailConfirmationSettings _settings;

        public clsStudentRegistrationService(
            IStudentRepository studentRepository,
            UserManager<IdentityUser<long>> userManager,
            IEmailSender emailSender,
            IBackgroundJobClient backgroundJobClient,
            IEmailConfirmationLinkFactory linkFactory,
            IOptions<clsEmailConfirmationSettings> settings)
        {
            _studentRepository = studentRepository;
            _userManager = userManager;
            _emailSender = emailSender;
            _backgroundJobClient = backgroundJobClient;
            _linkFactory = linkFactory;
            _settings = settings.Value;
        }

        public async Task<RegistrationResult> RegisterAsync(string userName, string email, string password)
        {
            if (string.IsNullOrWhiteSpace(userName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                return RegistrationResult.Failed("InvalidRequest", "User name, email and password are required.");
            }

            var dto = new StudentDto
            {
                Name = userName.Trim(),
                Email = email.Trim()
            };

            var (result, userId, _) = await _studentRepository.AddAsync(dto, password);

            if (!result.Succeeded)
            {
                return RegistrationResult.Failed(
                    "RegistrationFailed",
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return RegistrationResult.Failed("RegistrationFailed", "The account could not be created.");
            }

            var confirmationLink = await _linkFactory.CreateLinkAsync(user);
            EnqueueConfirmationEmail(dto.Email, confirmationLink);

            _backgroundJobClient.Schedule<IStudentRegistrationService>(
                service => service.DeleteIfUnconfirmedAsync(userId),
                TimeSpan.FromMinutes(_settings.AccountLifetimeMinutes));

            return RegistrationResult.Success();
        }

        public async Task<RegistrationResult> ResendConfirmationAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return RegistrationResult.Failed("InvalidEmail", "Email is required.");
            }

            var normalizedEmail = email.Trim().ToLowerInvariant();
            var user = await _userManager.FindByEmailAsync(normalizedEmail);

            // Anti-enumeration: an unknown or already-confirmed account answers exactly like a sent email.
            if (user is null || user.EmailConfirmed)
            {
                return RegistrationResult.Success();
            }

            var confirmationLink = await _linkFactory.CreateLinkAsync(user);
            EnqueueConfirmationEmail(normalizedEmail, confirmationLink);

            return RegistrationResult.Success();
        }

        private void EnqueueConfirmationEmail(string emailAddress, string confirmationLink)
        {
            var lifetimeMinutes = _settings.AccountLifetimeMinutes;

            _backgroundJobClient.Enqueue(() => _emailSender.SendAsync(
                emailAddress,
                "Confirm your email address",
                $"Confirm your email address to activate your account: {confirmationLink} " +
                $"The account is deleted automatically if it is not confirmed within {lifetimeMinutes} minutes of registration.",
                CancellationToken.None));
        }

        public async Task<RegistrationResult> ConfirmEmailAsync(long userId, string token)
        {
            if (userId <= 0 || string.IsNullOrWhiteSpace(token))
            {
                return RegistrationResult.Failed("InvalidToken", "The confirmation link is invalid or has expired.");
            }

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return RegistrationResult.Failed("InvalidToken", "The confirmation link is invalid or has expired.");
            }

            if (user.EmailConfirmed)
            {
                return RegistrationResult.Success();
            }

            var result = await _userManager.ConfirmEmailAsync(user, token);

            if (!result.Succeeded)
            {
                return RegistrationResult.Failed("InvalidToken", "The confirmation link is invalid or has expired.");
            }

            return RegistrationResult.Success();
        }

        public async Task DeleteIfUnconfirmedAsync(long userId)
        {
            await _studentRepository.DeleteIfUnconfirmedAsync(userId);
        }
    }
}
