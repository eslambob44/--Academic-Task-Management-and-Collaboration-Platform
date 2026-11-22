using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Interfaces;

public interface IDoctorRepository
{
    Task<DoctorResponseDTO?> GetByIdAsync(long id);
    Task<DoctorResponseDTO?> GetByUserIdAsync(long userId);
    Task<DoctorResponseDTO?> GetByEmailAsync(string email);
    Task<IReadOnlyList<DoctorResponseDTO>> GetAllAsync();
    Task<(IdentityResult Result, long UserId, long DoctorId)> AddAsync(DoctorDto dto, string password);
}
