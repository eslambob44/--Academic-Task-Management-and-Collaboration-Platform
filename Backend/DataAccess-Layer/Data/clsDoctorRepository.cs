using DataAccess_Layer.Constants;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsDoctorRepository : IDoctorRepository
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser<long>> _userManager;

    public clsDoctorRepository(
        ApplicationDbContext context,
        UserManager<IdentityUser<long>> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public Task<DoctorResponseDTO?> GetByIdAsync(long id) =>
        _context.Doctors
            .Where(x => x.Id == id && !x.IsDeleted)
            .Select(x => new DoctorResponseDTO
            {
                Id = x.Id,
                UserId = x.UserId,
                AdminId = x.AdminId,
                DepartmentId = x.DepartmentId,
                DepartmentName = x.Department!.Name,
                Name = x.User!.UserName!,
                Email = x.User!.Email!,
                EmailConfirmed = x.User!.EmailConfirmed,
                IsDeleted = x.IsDeleted,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public Task<Doctor?> GetEntityByIdAsync(long id) =>
        _context.Doctors
            .Where(x => x.Id == id)
            .Include(x => x.User)
            .FirstOrDefaultAsync();

    public Task<DoctorResponseDTO?> GetByUserIdAsync(long userId) =>
        _context.Doctors
            .Where(x => x.UserId == userId && !x.IsDeleted)
            .Select(x => new DoctorResponseDTO
            {
                Id = x.Id,
                UserId = x.UserId,
                AdminId = x.AdminId,
                DepartmentId = x.DepartmentId,
                DepartmentName = x.Department!.Name,
                Name = x.User!.UserName!,
                Email = x.User!.Email!,
                EmailConfirmed = x.User!.EmailConfirmed,
                IsDeleted = x.IsDeleted,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public Task<DoctorResponseDTO?> GetByEmailAsync(string email) =>
        _context.Doctors
            .Where(x => x.User!.Email == email && !x.IsDeleted)
            .Select(x => new DoctorResponseDTO
            {
                Id = x.Id,
                UserId = x.UserId,
                AdminId = x.AdminId,
                DepartmentId = x.DepartmentId,
                DepartmentName = x.Department!.Name,
                Name = x.User!.UserName!,
                Email = x.User!.Email!,
                EmailConfirmed = x.User!.EmailConfirmed,
                IsDeleted = x.IsDeleted,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<DoctorResponseDTO>> GetAllAsync() =>
        await _context.Doctors
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.User!.UserName)
            .Select(x => new DoctorResponseDTO
            {
                Id = x.Id,
                UserId = x.UserId,
                AdminId = x.AdminId,
                DepartmentId = x.DepartmentId,
                DepartmentName = x.Department!.Name,
                Name = x.User!.UserName!,
                Email = x.User!.Email!,
                EmailConfirmed = x.User!.EmailConfirmed,
                IsDeleted = x.IsDeleted,
                CreatedAtUtc = x.CreatedAtUtc
            })
            .ToListAsync();

    public async Task<(IdentityResult Result, long UserId, long DoctorId)> AddAsync(DoctorDto dto, string password)
    {
        ArgumentNullException.ThrowIfNull(dto);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var user = new IdentityUser<long>
        {
            UserName = dto.Name,
            Email = dto.Email,
            EmailConfirmed = false
        };

        var userResult = await _userManager.CreateAsync(user, password);

        if (!userResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (userResult, 0, 0);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, clsSystemRoles.Doctor);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (roleResult, 0, 0);
        }

        var doctor = new Doctor
        {
            UserId = user.Id,
            AdminId = dto.AdminId,
            DepartmentId = dto.DepartmentId,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.Doctors.Add(doctor);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return (IdentityResult.Success, user.Id, doctor.Id);
    }

    public async Task<IdentityResult> UpdateAsync(
        long doctorId,
        string userName,
        string email,
        long departmentId)
    {
        var doctor = await _context.Doctors
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == doctorId && !x.IsDeleted);

        if (doctor?.User is null)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "DoctorNotFound",
                Description = "The doctor could not be found."
            });
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        doctor.User.UserName = userName.Trim();
        doctor.User.Email = email.Trim();

        var result = await _userManager.UpdateAsync(doctor.User);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            return result;
        }

        doctor.DepartmentId = departmentId;
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return IdentityResult.Success;
    }

    public async Task<IdentityResult> ChangeUserNameAsync(long doctorId, string userName)
    {
        var doctor = await _context.Doctors
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == doctorId && !x.IsDeleted);

        if (doctor?.User is null)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "DoctorNotFound",
                Description = "The doctor could not be found."
            });
        }

        doctor.User.UserName = userName.Trim();
        return await _userManager.UpdateAsync(doctor.User);
    }

    public async Task<IdentityResult> ChangePasswordAsync(
        long doctorId,
        string currentPassword,
        string newPassword)
    {
        var doctor = await _context.Doctors
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == doctorId && !x.IsDeleted);

        if (doctor?.User is null)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "DoctorNotFound",
                Description = "The doctor could not be found."
            });
        }

        return await _userManager.ChangePasswordAsync(doctor.User, currentPassword, newPassword);
    }

    public async Task<bool> SoftDeleteAsync(long doctorId)
    {
        var doctor = await _context.Doctors
            .FirstOrDefaultAsync(x => x.Id == doctorId && !x.IsDeleted);

        if (doctor is null)
        {
            return false;
        }

        doctor.IsDeleted = true;
        await _context.SaveChangesAsync();

        return true;
    }
}
