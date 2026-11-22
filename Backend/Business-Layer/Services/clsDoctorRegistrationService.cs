using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using DataAccess_Layer.Models;
using Hangfire;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services
{
    public class clsDoctorRegistrationService : IDoctorRegistrationService
    {
        private const int ConfirmationSendAttempts = 5;

        private readonly IDoctor _doctor;
        private readonly IAdmin _admin;
        private readonly IDepartment _department;
        private readonly IEmailConfirmationService _confirmationService;
        private readonly IBackgroundJobClient _backgroundJobClient;
        private readonly IEmailSender _emailSender;
        private readonly clsEmailConfirmationSettings _settings;

        public clsDoctorRegistrationService(
            IDoctor doctor,
            IAdmin admin,
            IDepartment department,
            IEmailConfirmationService confirmationService,
            IBackgroundJobClient backgroundJobClient,
            IEmailSender emailSender,
            IOptions<clsEmailConfirmationSettings> settings)
        {
            _doctor = doctor;
            _admin = admin;
            _department = department;
            _confirmationService = confirmationService;
            _backgroundJobClient = backgroundJobClient;
            _emailSender = emailSender;
            _settings = settings.Value;

            if (string.IsNullOrWhiteSpace(_settings.DoctorConfirmPath))
            {
                throw new InvalidOperationException("EmailConfirmation:DoctorConfirmPath is not configured.");
            }
        }

        public async Task<RegistrationResult> AddDoctorAsync(
            long adminId,
            string userName,
            string email,
            string password,
            long departmentId)
        {
            if (adminId <= 0 ||
                string.IsNullOrWhiteSpace(userName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                departmentId <= 0)
            {
                return RegistrationResult.Failed(
                    "InvalidRequest",
                    "Admin, user name, email, password and department are required.");
            }

            var admin = await _admin.findById(adminId);
            if (admin is null)
            {
                return RegistrationResult.Failed("AdminNotFound", "The admin could not be found.");
            }

            var department = await _department.findById(departmentId);
            if (department is null)
            {
                return RegistrationResult.Failed("DepartmentNotFound", "The department could not be found.");
            }

            var dto = new DoctorDto
            {
                AdminId = adminId,
                DepartmentId = department.Id,
                Name = userName.Trim(),
                Email = email.Trim()
            };

            _doctor.CopyFromDto(dto);

            var result = await _doctor.AddAsync(password);

            if (!result.Succeeded)
            {
                return RegistrationResult.Failed(
                    "RegistrationFailed",
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            var userId = _doctor.UserId;
            var confirmPath = _settings.DoctorConfirmPath;

            _backgroundJobClient.Enqueue<IDoctorRegistrationService>(service =>
                service.SendConfirmationEmailAsync(userId, confirmPath, adminId));

            return RegistrationResult.Success();
        }

        public async Task<RegistrationResult> ResendConfirmationAsync(long doctorId)
        {
            var doctor = await _doctor.findById(doctorId);
            if (doctor is null)
            {
                return RegistrationResult.Failed("DoctorNotFound", "The doctor could not be found.");
            }

            if (doctor.EmailConfirmed)
            {
                return RegistrationResult.Failed(
                    "EmailAlreadyConfirmed",
                    "The doctor's email is already confirmed.");
            }

            if (string.IsNullOrWhiteSpace(doctor.Email))
            {
                return RegistrationResult.Failed("DoctorEmailMissing", "The doctor has no email address.");
            }

            var userId = doctor.UserId;
            var confirmPath = _settings.DoctorConfirmPath;
            var adminId = doctor.AdminId;

            _backgroundJobClient.Enqueue<IDoctorRegistrationService>(service =>
                service.SendConfirmationEmailAsync(userId, confirmPath, adminId));

            return RegistrationResult.Success();
        }

        public async Task SendConfirmationEmailAsync(long userId, string confirmPath, long adminId)
        {
            for (var attempt = 0; attempt < ConfirmationSendAttempts; attempt++)
            {
                var sendResult = await _confirmationService.SendConfirmationAsync(
                    userId,
                    confirmPath,
                    includeDeletionNotice: false);

                if (sendResult.Succeeded)
                {
                    return;
                }
            }

            var admin = await _admin.findById(adminId);
            if (admin is null || string.IsNullOrWhiteSpace(admin.Email))
            {
                return;
            }

            var doctor = await _doctor.findByUserId(userId);
            if (doctor is null)
            {
                return;
            }

            await _emailSender.SendAsync(
                admin.Email,
                "Doctor confirmation email could not be sent",
                $"The confirmation email for doctor {doctor.Email} could not be sent after {ConfirmationSendAttempts} attempts.",
                CancellationToken.None);
        }
    }
}
