using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Interfaces;

public interface IDoctorRepository
{
    Task<DoctorDto?> GetByIdAsync(long id);
    Task<DoctorDto?> GetByUserIdAsync(long userId);
    Task<DoctorDto?> GetByEmailAsync(string email);
    Task<(IdentityResult Result, long Id)> AddAsync(DoctorDto dto, string password);
}
