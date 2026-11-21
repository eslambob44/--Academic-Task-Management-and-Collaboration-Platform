using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly ApplicationDbContext _context;

    public clsRefreshTokenRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<RefreshToken?> GetByHashAsync(string tokenHash) =>
        _context.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash);

    public Task<RefreshToken?> GetByUserIdAsync(long userId) =>
        _context.RefreshTokens.FirstOrDefaultAsync(x => x.UserId == userId);

    public async Task AddAsync(RefreshToken refreshToken)
    {
        await _context.RefreshTokens.AddAsync(refreshToken);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(RefreshToken refreshToken)
    {
        _context.RefreshTokens.Update(refreshToken);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(RefreshToken refreshToken)
    {
        _context.RefreshTokens.Remove(refreshToken);
        await _context.SaveChangesAsync();
    }
}
