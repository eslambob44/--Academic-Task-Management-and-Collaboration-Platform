using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsPasswordResetService : IPasswordResetService
    {
        private const string InvalidCodeErrorCode = "InvalidCode";
        private const string InvalidCodeDescription = "The code is invalid or has expired. Please request a new one.";

        private readonly IPasswordResetRepository _resetRepo;
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly IEmailConfirmationLinkFactory _linkFactory;
        private readonly clsPasswordResetSettings _settings;

        public clsPasswordResetService(
            IPasswordResetRepository resetRepo,
            UserManager<IdentityUser<long>> userManager,
            IEmailSender emailSender,
            IBackgroundJobClient backgroundJobClient,
            IEmailConfirmationLinkFactory linkFactory,
            IOptions<clsPasswordResetSettings> settings)
        {
            _resetRepo = resetRepo;
            _userManager = userManager;
            _emailSender = emailSender;
            _backgroundJobClient = backgroundJobClient;
            _linkFactory = linkFactory;
            _settings = settings.Value;

            if (string.IsNullOrWhiteSpace(_settings.HmacKey))
            {
                throw new InvalidOperationException("PasswordReset:HmacKey is not configured.");
            }
        }

        public async Task<ResetResult> RequestPasswordResetAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return ResetResult.Failed("InvalidEmail", "Email is required.");
            }

            var normalizedEmail = NormalizeEmail(email);
            var user = await _userManager.FindByEmailAsync(normalizedEmail);

            // Anti-enumeration: an unknown address must look exactly like a known one.
            if (user == null)
            {
                return ResetResult.Success();
            }

            if (!user.EmailConfirmed)
            {
                var confirmationLink = await _linkFactory.CreateLinkAsync(user);

                _backgroundJobClient.Enqueue(() => _emailSender.SendAsync(
                    normalizedEmail,
                    "Confirm your email address",
                    "We received a password reset request for this email address, but it is not confirmed yet. " +
                    $"Confirm your email address first: {confirmationLink} " +
                    "Then request a new reset code.",
                    CancellationToken.None));

                return ResetResult.Success();
            }

            await _resetRepo.DeleteExpiredAsync(normalizedEmail);

            var existing = await _resetRepo.GetLatestActiveAsync(normalizedEmail);
            if (existing != null &&
                (DateTime.UtcNow - existing.GeneratedAt).TotalSeconds < _settings.ResendCooldownSeconds)
            {
                return ResetResult.Failed(
                    "CooldownActive",
                    $"Please wait {_settings.ResendCooldownSeconds} seconds from the previous code generation before requesting a new one.");
            }

            var code = RandomNumberGenerator.GetInt32(_settings.CodeMin, _settings.CodeMax).ToString();
            var now = DateTime.UtcNow;

            var resetEntity = new PasswordResetCode
            {
                Email = normalizedEmail,
                CodeHash = HashCode(code),
                GeneratedAt = now,
                ExpiresAt = now.AddMinutes(_settings.CodeLifetimeMinutes),
                FailedAttempts = 0
            };

            await _resetRepo.AddAsync(resetEntity);

            _backgroundJobClient.Enqueue(() => _emailSender.SendAsync(
                normalizedEmail,
                "Password Reset Code",
                $"Your password reset code is: {code}",
                CancellationToken.None));

            return ResetResult.Success();
        }

        public async Task<ResetResult> VerifyCodeAsync(string email, string code)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            var normalizedEmail = NormalizeEmail(email);
            var user = await _userManager.FindByEmailAsync(normalizedEmail);

            // Unknown or unconfirmed accounts can never have a code, so they get the generic answer.
            if (user == null || !user.EmailConfirmed)
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            var activeCode = await _resetRepo.GetLatestActiveAsync(normalizedEmail);
            if (activeCode == null)
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            if (activeCode.FailedAttempts >= _settings.MaxAttempts)
            {
                return ResetResult.Failed(
                    "TooManyAttempts",
                    "Maximum incorrect attempt limit reached. Please request a new code.");
            }

            if (!IsCodeCorrect(code.Trim(), activeCode.CodeHash))
            {
                activeCode.FailedAttempts++;
                await _resetRepo.UpdateAsync(activeCode);
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            // A correct code is left untouched: ResetPasswordAsync still consumes it.
            return ResetResult.Success();
        }

        public async Task<ResetResult> ResetPasswordAsync(string email, string code, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            var normalizedEmail = NormalizeEmail(email);
            var user = await _userManager.FindByEmailAsync(normalizedEmail);

            // Unknown or unconfirmed accounts can never have a code, so they get the generic answer.
            if (user == null || !user.EmailConfirmed)
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            var activeCode = await _resetRepo.GetLatestActiveAsync(normalizedEmail);
            if (activeCode == null)
            {
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            if (activeCode.FailedAttempts >= _settings.MaxAttempts)
            {
                return ResetResult.Failed(
                    "TooManyAttempts",
                    "Maximum incorrect attempt limit reached. Please request a new code.");
            }

            if (!IsCodeCorrect(code.Trim(), activeCode.CodeHash))
            {
                activeCode.FailedAttempts++;
                await _resetRepo.UpdateAsync(activeCode);
                return ResetResult.Failed(InvalidCodeErrorCode, InvalidCodeDescription);
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

            if (!result.Succeeded)
            {
                // The code is kept so the user can retry with a valid password.
                return ResetResult.Failed(
                    "PasswordPolicyFailed",
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            await _resetRepo.DeleteAsync(activeCode);
            return ResetResult.Success();
        }

        private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

        private string HashCode(string code) =>
            clsHashUtility.ComputeHmacSha256Hash(code, _settings.HmacKey);

        private bool IsCodeCorrect(string inputCode, string storedCodeHash) =>
            clsHashUtility.FixedTimeEquals(HashCode(inputCode), storedCodeHash);
    }
}
