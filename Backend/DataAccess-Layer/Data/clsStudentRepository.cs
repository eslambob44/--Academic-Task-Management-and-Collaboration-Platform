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
                StudentCardId = x.StudentCardId,
                DepartmentId = x.DepartmentId,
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
                StudentCardId = x.StudentCardId,
                DepartmentId = x.DepartmentId,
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
                StudentCardId = x.StudentCardId,
                DepartmentId = x.DepartmentId,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public Task<bool> StudentCardIdExistsAsync(string studentCardId) =>
        _context.Students.AnyAsync(x => x.StudentCardId == studentCardId);

    public async Task<(IdentityResult Result, long UserId, long StudentId)> AddAsync(StudentDto dto, string password)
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

        var roleResult = await _userManager.AddToRoleAsync(user, clsSystemRoles.Student);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return (roleResult, 0, 0);
        }

        var student = new Student { UserId = user.Id, StudentCardId = dto.StudentCardId, DepartmentId = dto.DepartmentId };
        _context.Students.Add(student);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return (IdentityResult.Success, user.Id, student.Id);
    }

    public async Task<bool> DeleteIfUnconfirmedAsync(long userId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var user = await _context.Users.FirstOrDefaultAsync(x => x.Id == userId);

        if (user is null || user.EmailConfirmed)
        {
            await transaction.RollbackAsync();
            return false;
        }

        var student = await _context.Students.FirstOrDefaultAsync(x => x.UserId == userId);

        if (student is not null)
        {
            _context.Students.Remove(student);
            await _context.SaveChangesAsync();
        }

        var deleteResult = await _userManager.DeleteAsync(user);

        if (!deleteResult.Succeeded)
        {
            await transaction.RollbackAsync();
            return false;
        }

        await transaction.CommitAsync();

        return true;
    }

    public async Task<IdentityResult> ChangePasswordAsync(
        long studentId,
        string currentPassword,
        string newPassword)
    {
        var student = await _context.Students
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == studentId);

        if (student?.User is null)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "StudentNotFound",
                Description = "The student could not be found."
            });
        }

        return await _userManager.ChangePasswordAsync(student.User, currentPassword, newPassword);
    }
}
