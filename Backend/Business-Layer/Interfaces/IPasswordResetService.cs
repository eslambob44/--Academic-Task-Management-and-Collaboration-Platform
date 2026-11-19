using System.Threading.Tasks;
using Business_Layer.Models;

namespace Business_Layer.Interfaces
{
    public interface IPasswordResetService
    {
        Task<ResetResult> RequestPasswordResetAsync(string email);
        Task<ResetResult> VerifyCodeAsync(string email, string code);
        Task<ResetResult> ResetPasswordAsync(string email, string code, string newPassword);
    }
}
