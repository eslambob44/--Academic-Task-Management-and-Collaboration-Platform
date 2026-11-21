using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;

namespace DataAccess_Layer.Data
{
    public class clsPasswordResetRepository : IPasswordResetRepository
    {
        private readonly ApplicationDbContext _context;

        public clsPasswordResetRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<PasswordResetCode?> GetLatestActiveAsync(string email)
        {
            var now = DateTime.UtcNow;

            return await _context.Set<PasswordResetCode>()
                .Where(x => x.Email == email && x.ExpiresAt > now)
                .OrderByDescending(x => x.GeneratedAt)
                .FirstOrDefaultAsync();
        }

        public async Task AddAsync(PasswordResetCode resetCode)
        {
            await _context.Set<PasswordResetCode>().AddAsync(resetCode);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(PasswordResetCode resetCode)
        {
            _context.Set<PasswordResetCode>().Update(resetCode);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(PasswordResetCode resetCode)
        {
            _context.Set<PasswordResetCode>().Remove(resetCode);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteExpiredAsync(string email)
        {
            var now = DateTime.UtcNow;

            await _context.Set<PasswordResetCode>()
                .Where(x => x.Email == email && x.ExpiresAt <= now)
                .ExecuteDeleteAsync();
        }
    }
}
