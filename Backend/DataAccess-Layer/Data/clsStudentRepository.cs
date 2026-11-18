using DataAccess_Layer.Constants;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsStudentRepository : IStudentRepository
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser<long>> _userManager;

    public clsStudentRepository(
        ApplicationDbContext context,
        UserManager<IdentityUser<long>> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public Task<StudentDto?> GetByIdAsync(long id) =>
        _context.Students
            .Where(x => x.Id == id)
            .Select(x => new StudentDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<StudentDto?> GetByUserIdAsync(long userId) =>
        _context.Students
            .Where(x => x.UserId == userId)
            .Select(x => new StudentDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<StudentDto?> GetByEmailAsync(string email) =>
        _context.Students
            .Where(x => x.User!.Email == email)
            .Select(x => new StudentDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public async Task<(IdentityResult Result, long Id)> AddAsync(StudentDto dto, string password)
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
            return (userResult, 0);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, clsSystemRoles.Student);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (roleResult, 0);
        }

        var student = new Student { UserId = user.Id };
        _context.Students.Add(student);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return (IdentityResult.Success, student.Id);
    }
}
