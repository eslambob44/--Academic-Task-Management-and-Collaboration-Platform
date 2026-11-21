using System.Threading.Tasks;
using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Interfaces
{
    public interface IPasswordResetRepository
    {
        Task<PasswordResetCode?> GetLatestActiveAsync(string email);
        Task AddAsync(PasswordResetCode resetCode);
        Task UpdateAsync(PasswordResetCode resetCode);
        Task DeleteAsync(PasswordResetCode resetCode);
        Task DeleteExpiredAsync(string email);
    }
}
