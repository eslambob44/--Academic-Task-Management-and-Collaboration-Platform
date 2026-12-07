using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Business_Layer.Services
{
    public class clsStudent : IStudent
    {
        private readonly IStudentRepository _studentRepository;
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly SignInManager<IdentityUser<long>> _signInManager;

        public long Id { get; private set; } = -1;
        public long UserId { get; private set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string StudentCardId { get; set; } = string.Empty;
        public long DepartmentId { get; set; }


        public clsStudent(
            IStudentRepository studentRepository,
            UserManager<IdentityUser<long>> userManager,
            SignInManager<IdentityUser<long>> signInManager)
        {
            this._studentRepository = studentRepository;
            this._userManager = userManager;
            this._signInManager = signInManager;
        }


        public void CopyFromDto(StudentDto dto)
        {
            this.UserId = dto.UserId;
            this.Id= dto.Id;
            this.Name = dto.Name;
            this.Email = dto.Email;
            this.StudentCardId = dto.StudentCardId;
            this.DepartmentId = dto.DepartmentId;
        }

        public StudentDto GetDTO()
        {
            return new StudentDto
            {
                Id = this.Id,
                UserId = this.UserId,
                Name = this.Name,
                Email = this.Email,
                StudentCardId = this.StudentCardId,
                DepartmentId = this.DepartmentId
            };
        }

        async public Task<StudentDto?> findById(long Id)
        {
           return  await _studentRepository.GetByIdAsync(Id);
        }
        async public Task<StudentDto?> findByUserId(long UserId)
        {
            return await _studentRepository.GetByUserIdAsync(UserId);
        }
        async public Task<StudentDto?> findByEmail(string Email)
        {
            return await _studentRepository.GetByEmailAsync(Email);
        }

        async public Task<bool> StudentCardIdExistsAsync(string studentCardId)
        {
            return await _studentRepository.StudentCardIdExistsAsync(studentCardId);
        }

        async public Task<IdentityResult> AddAsync(string Password)
        {
            if (Id == -1) return IdentityResult.Failed(new IdentityError { Description = "can' add student" });
            if (string.IsNullOrWhiteSpace(Password)) return IdentityResult.Failed(new IdentityError { Description = "password is required" });

            var Result = await _studentRepository.AddAsync(GetDTO(), Password);
            if (Result.Result.Succeeded)
            {
                this.Id = Result.StudentId; 
                this.UserId = Result.UserId;
            }
            return Result.Result;
        }

        public async Task<bool> DeleteIfUnconfirmedAsync(long userId)
        {
            return await _studentRepository.DeleteIfUnconfirmedAsync(userId);
        }

        public string GetRole() => clsSystemRoles.Student;

        public async Task<(IdentityResult Result, IProfileDto? Profile)> GetProfile(string userNameOrEmail, string password)
        {
            var user = await _userManager.FindByEmailAsync(userNameOrEmail)
                       ?? await _userManager.FindByNameAsync(userNameOrEmail);

            if (user is null)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "InvalidCredentials",
                    Description = "Invalid username/email or password."
                }), null);
            }

            var signInResult = await _signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);

            if (signInResult.IsLockedOut)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "AccountLocked",
                    Description = "Account is locked. Try again later."
                }), null);
            }

            if (signInResult.IsNotAllowed)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "EmailNotConfirmed",
                    Description = "Email is not confirmed."
                }), null);
            }

            if (!signInResult.Succeeded)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "InvalidCredentials",
                    Description = "Invalid username/email or password."
                }), null);
            }

            var dto = await _studentRepository.GetByUserIdAsync(user.Id);

            if (dto is null)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "InvalidCredentials",
                    Description = "Invalid username/email or password."
                }), null);
            }

            return (IdentityResult.Success, dto);
        }

        public async Task<(IdentityResult Result, IProfileDto? Profile)> GetByUserId(long userId)
        {
            var dto = await _studentRepository.GetByUserIdAsync(userId);

            if (dto is null)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "ProfileNotFound",
                    Description = "No profile is linked to this user."
                }), null);
            }

            return (IdentityResult.Success, dto);
        }

        public async Task<OperationResult> ChangePasswordAsync(
            long studentId,
            string currentPassword,
            string newPassword)
        {
            if (studentId <= 0 ||
                string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword))
            {
                return OperationResult.Failed(
                    "InvalidRequest",
                    "Current password and new password are required.");
            }

            var student = await _studentRepository.GetByIdAsync(studentId);
            if (student is null)
            {
                return OperationResult.Failed("StudentNotFound", "The student could not be found.");
            }

            var result = await _studentRepository.ChangePasswordAsync(
                studentId,
                currentPassword,
                newPassword);

            if (!result.Succeeded)
            {
                var error = result.Errors.First();
                return OperationResult.Failed(
                    error.Code,
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            return OperationResult.Success();
        }
    }
}
