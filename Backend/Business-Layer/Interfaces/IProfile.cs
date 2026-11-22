using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces;

public interface IProfile
{
    long UserId { get; }
    string GetRole();
    Task<(IdentityResult Result, IProfileDto? Profile)> GetProfile(string userNameOrEmail, string password);
    Task<(IdentityResult Result, IProfileDto? Profile)> GetByUserId(long userId);

}
