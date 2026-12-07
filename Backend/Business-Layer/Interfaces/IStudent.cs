using Business_Layer.Models;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces;

public interface IStudent : IProfile
{
   
    Task<IdentityResult> AddAsync(string Password);
    Task<bool> DeleteIfUnconfirmedAsync(long userId);
    void CopyFromDto(StudentDto dto);
    StudentDto GetDTO();
    Task<bool> StudentCardIdExistsAsync(string studentCardId);
    Task<StudentDto?> findById(long Id);
    Task<StudentDto?> findByUserId(long UserId);
    Task<StudentDto?> findByEmail(string Email);
    Task<OperationResult> ChangePasswordAsync(long studentId, string currentPassword, string newPassword);
}
