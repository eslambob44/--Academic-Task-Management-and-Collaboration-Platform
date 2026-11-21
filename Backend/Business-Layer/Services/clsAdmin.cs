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
    public class clsAdmin : IProfile
    {
        private readonly IAdminRepository _adminRepository;
        private readonly UserManager<IdentityUser<long>> _userManager;
        private readonly SignInManager<IdentityUser<long>> _signInManager;

        public long Id { get; private set; } = -1;
        public long UserId { get; private set; }
        public string Name { get; set; }
        public string Email { get; set; }


        public clsAdmin(
            IAdminRepository adminRepository,
            UserManager<IdentityUser<long>> userManager,
            SignInManager<IdentityUser<long>> signInManager)
        {
            this._adminRepository = adminRepository;
            this._userManager = userManager;
            this._signInManager = signInManager;
        }


        public void CopyFromDto(AdminDto dto)
        {
            this.UserId = dto.UserId;
            this.Id = dto.Id;
            this.Name = dto.Name;
            this.Email = dto.Email;
        }

        public AdminDto GetDTO()
        {
            return new AdminDto
            {
                Id = this.Id,
                UserId = this.UserId,
                Name = this.Name,
                Email = this.Email
            };
        }

        async public Task<AdminDto?> findById(long Id)
        {
            return await _adminRepository.GetByIdAsync(Id);
        }
        async public Task<AdminDto?> findByUserId(long UserId)
        {
            return await _adminRepository.GetByUserIdAsync(UserId);
        }
        async public Task<AdminDto?> findByEmail(string Email)
        {
            return await _adminRepository.GetByEmailAsync(Email);
        }
        async public Task<AdminDto?> findByName(string UserName)
        {
            return await _adminRepository.GetByNameAsync(UserName);
        }

        public async Task<IdentityResult> ChangeEmail(long userId, string email)
        {
            return await _adminRepository.ChangeEmailAsync(userId, email);
        }

        async public Task<IdentityResult> AddAsync(string Password)
        {
            if (Id == -1) return IdentityResult.Failed(new IdentityError { Description = "can' add admin" });
            if (string.IsNullOrWhiteSpace(Password)) return IdentityResult.Failed(new IdentityError { Description = "password is required" });

            var Result = await _adminRepository.AddAsync(GetDTO(), Password);
            if (Result.Result.Succeeded)
            {
                this.Id = Result.Id;
            }
            return Result.Result;
        }

        public string GetRole() => clsSystemRoles.Admin;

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

            var dto = await _adminRepository.GetByUserIdAsync(user.Id);

            if (dto is null)
            {
                return (IdentityResult.Failed(new IdentityError
                {
                    Code = "ProfileNotFound",
                    Description = "No profile is linked to this account."
                }), null);
            }

            return (IdentityResult.Success, dto);
        }

        public async Task<(IdentityResult Result, IProfileDto? Profile)> GetByUserId(long userId)
        {
            var dto = await _adminRepository.GetByUserIdAsync(userId);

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
