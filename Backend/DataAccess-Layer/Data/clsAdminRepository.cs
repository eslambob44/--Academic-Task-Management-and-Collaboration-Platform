using DataAccess_Layer.Constants;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsAdminRepository : IAdminRepository
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser<long>> _userManager;

    public clsAdminRepository(
        ApplicationDbContext context,
        UserManager<IdentityUser<long>> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public Task<AdminDto?> GetByIdAsync(long id) =>
        _context.Admins
            .Where(x => x.Id == id)
            .Select(x => new AdminDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<AdminDto?> GetByUserIdAsync(long userId) =>
        _context.Admins
            .Where(x => x.UserId == userId)
            .Select(x => new AdminDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<AdminDto?> GetByEmailAsync(string email) =>
        _context.Admins
            .Where(x => x.User!.Email == email)
            .Select(x => new AdminDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<AdminDto?> GetByNameAsync(string userName) =>
        _context.Admins
            .Where(x => x.User!.UserName == userName)
            .Select(x => new AdminDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public async Task<IdentityResult> ChangeEmailAsync(long userId, string email)
    {
        var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userId);

        if (user is null)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "UserNotFound",
                Description = "No user is linked to this admin."
            });
        }

        user.Email = email;
        user.NormalizedEmail = email.ToUpperInvariant();

        await _context.SaveChangesAsync();

        return IdentityResult.Success;
    }

    public async Task<(IdentityResult Result, long Id)> AddAsync(AdminDto dto, string password)
    {
        ArgumentNullException.ThrowIfNull(dto);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var user = new IdentityUser<long>
        {
            UserName = dto.Name,
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email,
            EmailConfirmed = true
        };

        var userResult = await _userManager.CreateAsync(user, password);

        if (!userResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (userResult, 0);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, clsSystemRoles.Admin);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (roleResult, 0);
        }

        var admin = new Admin { UserId = user.Id };
        _context.Admins.Add(admin);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return (IdentityResult.Success, admin.Id);
    }
}
