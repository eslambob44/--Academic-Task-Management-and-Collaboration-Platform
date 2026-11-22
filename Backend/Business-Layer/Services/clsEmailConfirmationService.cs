using System;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsEmailConfirmationService : IEmailConfirmationService
    {
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly IEmailConfirmationLinkFactory _linkFactory;
        private readonly clsEmailConfirmationSettings _settings;

        public clsEmailConfirmationService(
            UserManager<IdentityUser<long>> userManager,
            IEmailSender emailSender,
            IBackgroundJobClient backgroundJobClient,
            IEmailConfirmationLinkFactory linkFactory,
            IOptions<clsEmailConfirmationSettings> settings)
        {
            _userManager = userManager;
            _emailSender = emailSender;
            _backgroundJobClient = backgroundJobClient;
            _linkFactory = linkFactory;
            _settings = settings.Value;
        }

        public async Task<RegistrationResult> SendConfirmationAsync(long userId, string confirmPath, bool includeDeletionNotice)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return RegistrationResult.Failed("RegistrationFailed", "The account could not be created.");
            }

            var confirmationLink = await _linkFactory.CreateLinkAsync(user, confirmPath);
            EnqueueConfirmationEmail(user.Email ?? string.Empty, confirmationLink, includeDeletionNotice);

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
            EnqueueConfirmationEmail(normalizedEmail, confirmationLink, includeDeletionNotice: true);

            return RegistrationResult.Success();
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

        private void EnqueueConfirmationEmail(string emailAddress, string confirmationLink, bool includeDeletionNotice)
        {
            var message = $"Confirm your email address to activate your account: {confirmationLink}";

            if (includeDeletionNotice)
            {
                var lifetimeMinutes = _settings.AccountLifetimeMinutes;
                message += $" The account is deleted automatically if it is not confirmed within {lifetimeMinutes} minutes of registration.";
            }

            _backgroundJobClient.Enqueue(() => _emailSender.SendAsync(
                emailAddress,
                "Confirm your email address",
                message,
                CancellationToken.None));
        }
    }
}
