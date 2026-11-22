using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces;

public interface IAdmin : IProfile
{
    void CopyFromDto(AdminDto dto);
    AdminDto GetDTO();
    Task<AdminDto?> findById(long Id);
    Task<AdminDto?> findByUserId(long UserId);
    Task<AdminDto?> findByEmail(string Email);
    Task<AdminDto?> findByName(string UserName);
    Task<IdentityResult> ChangeEmail(long userId, string email);
    Task<IdentityResult> AddAsync(string Password);
}
