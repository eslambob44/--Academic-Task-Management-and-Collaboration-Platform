using System;
using System.Linq;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using DataAccess_Layer.Models;
using Hangfire;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsStudentRegistrationService : IStudentRegistrationService
    {
        private readonly IStudent _student;
        private readonly IDepartment _department;
        private readonly IEmailConfirmationService _confirmationService;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly clsEmailConfirmationSettings _settings;

        public clsStudentRegistrationService(
            IStudent student,
            IDepartment department,
            IEmailConfirmationService confirmationService,
            IBackgroundJobClient backgroundJobClient,
            IOptions<clsEmailConfirmationSettings> settings)
        {
            _student = student;
            _department = department;
            _confirmationService = confirmationService;
            _backgroundJobClient = backgroundJobClient;
            _settings = settings.Value;
        }

        public async Task<RegistrationResult> RegisterAsync(string userName, string email, string password, string studentCardId, long departmentId)
        {
            if (string.IsNullOrWhiteSpace(userName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(studentCardId) ||
                departmentId <= 0)
            {
                return RegistrationResult.Failed("InvalidRequest", "User name, email, password, student card ID and department are required.");
            }

            var normalizedCardId = studentCardId.Trim();

            if (!System.Text.RegularExpressions.Regex.IsMatch(normalizedCardId, @"^\d{9}$"))
            {
                return RegistrationResult.Failed("InvalidRequest", "Student card ID must be exactly 9 digits.");
            }

            if (await _student.StudentCardIdExistsAsync(normalizedCardId))
            {
                return RegistrationResult.Failed("StudentIdTaken", "This student card ID is already in use.");
            }

            var department = await _department.findById(departmentId);
            if (department is null)
            {
                return RegistrationResult.Failed("DepartmentNotFound", "The department could not be found.");
            }

            var dto = new StudentDto
            {
                Name = userName.Trim(),
                Email = email.Trim(),
                StudentCardId = normalizedCardId,
                DepartmentId = department.Id
            };

            _student.CopyFromDto(dto);

            var result = await _student.AddAsync(password);

            if (!result.Succeeded)
            {
                return RegistrationResult.Failed(
                    "RegistrationFailed",
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            var userId = _student.UserId;

            var sendResult = await _confirmationService.SendConfirmationAsync(userId, _settings.ConfirmPath, includeDeletionNotice: true);
            if (!sendResult.Succeeded)
            {
                return sendResult;
            }

            _backgroundJobClient.Schedule<IStudentRegistrationService>(
                service => service.DeleteIfUnconfirmedAsync(userId),
                TimeSpan.FromMinutes(_settings.AccountLifetimeMinutes));

            return RegistrationResult.Success();
        }

        public async Task<RegistrationResult> ResendConfirmationAsync(string email)
        {
            return await _confirmationService.ResendConfirmationAsync(email);
        }

        public async Task<RegistrationResult> ConfirmEmailAsync(long userId, string token)
        {
            return await _confirmationService.ConfirmEmailAsync(userId, token);
        }

        public async Task DeleteIfUnconfirmedAsync(long userId)
        {
            await _student.DeleteIfUnconfirmedAsync(userId);
        }
    }
}
