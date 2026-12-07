using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Interfaces;

public interface IStudentRepository
{
    Task<StudentDto?> GetByIdAsync(long id);
    Task<StudentDto?> GetByUserIdAsync(long userId);
    Task<StudentDto?> GetByEmailAsync(string email);
    Task<bool> StudentCardIdExistsAsync(string studentCardId);
    Task<(IdentityResult Result, long UserId, long StudentId)> AddAsync(StudentDto dto, string password);
    Task<bool> DeleteIfUnconfirmedAsync(long userId);
    Task<IdentityResult> ChangePasswordAsync(long studentId, string currentPassword, string newPassword);
}
