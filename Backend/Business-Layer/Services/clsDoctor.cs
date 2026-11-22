using Business_Layer.Interfaces;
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
    public class clsDoctor : IDoctor
    {
        private readonly IDoctorRepository _doctorRepository;
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly SignInManager<IdentityUser<long>> _signInManager;

        public long Id { get; private set; } = -1;
        public long UserId { get; private set; }
        public long AdminId { get; private set; }
        public long DepartmentId { get; private set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public bool EmailConfirmed { get; private set; }


        public clsDoctor(
            IDoctorRepository doctorRepository,
            UserManager<IdentityUser<long>> userManager,
            SignInManager<IdentityUser<long>> signInManager)
        {
            this._doctorRepository = doctorRepository;
            this._userManager = userManager;
            this._signInManager = signInManager;
        }


        public void CopyFromDto(DoctorDto dto)
        {
            this.UserId = dto.UserId;
            this.AdminId = dto.AdminId;
            this.DepartmentId = dto.DepartmentId;
            this.Id = dto.Id;
            this.Name = dto.Name;
            this.Email = dto.Email;
            this.EmailConfirmed = dto.EmailConfirmed;
        }

        public DoctorDto GetDTO()
        {
            return new DoctorDto
            {
                Id = this.Id,
                UserId = this.UserId,
                AdminId = this.AdminId,
                DepartmentId = this.DepartmentId,
                Name = this.Name,
                Email = this.Email,
                EmailConfirmed = this.EmailConfirmed
            };
        }

        async public Task<DoctorResponseDTO?> findById(long Id)
        {
            return await _doctorRepository.GetByIdAsync(Id);
        }
        async public Task<DoctorResponseDTO?> findByUserId(long UserId)
        {
            return await _doctorRepository.GetByUserIdAsync(UserId);
        }
        async public Task<DoctorResponseDTO?> findByEmail(string Email)
        {
            return await _doctorRepository.GetByEmailAsync(Email);
        }
        async public Task<IReadOnlyList<DoctorResponseDTO>> getAll()
        {
            return await _doctorRepository.GetAllAsync();
        }

        async public Task<IdentityResult> AddAsync(string Password)
        {
            if (Id == -1) return IdentityResult.Failed(new IdentityError { Description = "can' add doctor" });
            if (string.IsNullOrWhiteSpace(Password)) return IdentityResult.Failed(new IdentityError { Description = "password is required" });

            var Result = await _doctorRepository.AddAsync(GetDTO(), Password);
            if (Result.Result.Succeeded)
            {
                this.Id = Result.DoctorId;
                this.UserId = Result.UserId;
            }
            return Result.Result;
        }

        public string GetRole() => clsSystemRoles.Doctor;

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

            var dto = await _doctorRepository.GetByUserIdAsync(user.Id);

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
            var dto = await _doctorRepository.GetByUserIdAsync(userId);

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
    }
}
