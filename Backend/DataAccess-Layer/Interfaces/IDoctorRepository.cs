using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Interfaces;

public interface IDoctorRepository
{
    Task<DoctorResponseDTO?> GetByIdAsync(long id);
    Task<Doctor?> GetEntityByIdAsync(long id);
    Task<DoctorResponseDTO?> GetByUserIdAsync(long userId);
    Task<DoctorResponseDTO?> GetByEmailAsync(string email);
    Task<IReadOnlyList<DoctorResponseDTO>> GetAllAsync();
    Task<(IdentityResult Result, long UserId, long DoctorId)> AddAsync(DoctorDto dto, string password);
    Task<IdentityResult> UpdateAsync(long doctorId, string userName, string email, long departmentId);
    Task<IdentityResult> ChangeUserNameAsync(long doctorId, string userName);
    Task<IdentityResult> ChangePasswordAsync(long doctorId, string currentPassword, string newPassword);
    Task<bool> SoftDeleteAsync(long doctorId);
}
