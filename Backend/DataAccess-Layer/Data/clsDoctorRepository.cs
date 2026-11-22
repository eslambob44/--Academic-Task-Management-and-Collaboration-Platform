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
            .Where(x => x.Id == id)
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
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public Task<DoctorResponseDTO?> GetByUserIdAsync(long userId) =>
        _context.Doctors
            .Where(x => x.UserId == userId)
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
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public Task<DoctorResponseDTO?> GetByEmailAsync(string email) =>
        _context.Doctors
            .Where(x => x.User!.Email == email)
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
                CreatedAtUtc = x.CreatedAtUtc
            })
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<DoctorResponseDTO>> GetAllAsync() =>
        await _context.Doctors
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
}
