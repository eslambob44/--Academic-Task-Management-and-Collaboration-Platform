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

    public Task<DoctorDto?> GetByIdAsync(long id) =>
        _context.Doctors
            .Where(x => x.Id == id)
            .Select(x => new DoctorDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<DoctorDto?> GetByUserIdAsync(long userId) =>
        _context.Doctors
            .Where(x => x.UserId == userId)
            .Select(x => new DoctorDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<DoctorDto?> GetByEmailAsync(string email) =>
        _context.Doctors
            .Where(x => x.User!.Email == email)
            .Select(x => new DoctorDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public async Task<(IdentityResult Result, long Id)> AddAsync(DoctorDto dto, string password)
    {
        ArgumentNullException.ThrowIfNull(dto);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var user = new IdentityUser<long>
        {
            UserName = dto.Name,
            Email = dto.Email,
            EmailConfirmed = true
        };

        var userResult = await _userManager.CreateAsync(user, password);

        if (!userResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (userResult, 0);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, clsSystemRoles.Doctor);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (roleResult, 0);
        }

        var doctor = new Doctor { UserId = user.Id };
        _context.Doctors.Add(doctor);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return (IdentityResult.Success, doctor.Id);
    }
}
