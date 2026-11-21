using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Interfaces;

public interface IAdminRepository
{
    Task<AdminDto?> GetByIdAsync(long id);
    Task<AdminDto?> GetByUserIdAsync(long userId);
    Task<AdminDto?> GetByEmailAsync(string email);
    Task<AdminDto?> GetByNameAsync(string userName);
    Task<(IdentityResult Result, long Id)> AddAsync(AdminDto dto, string password);
    Task<IdentityResult> ChangeEmailAsync(long userId, string email);
}
