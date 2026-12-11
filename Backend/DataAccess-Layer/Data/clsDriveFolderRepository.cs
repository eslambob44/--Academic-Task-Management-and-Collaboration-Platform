using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsDriveFolderRepository : IDriveFolderRepository
{
    private readonly ApplicationDbContext _context;

    public clsDriveFolderRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<DriveFolder?> GetByUploadIdAsync(string uploadId) =>
        _context.DriveFolders
            .FirstOrDefaultAsync(x => x.UploadId == uploadId);

    public Task<DriveFolder?> GetByDriveFolderIdAsync(string driveFolderId) =>
        _context.DriveFolders
            .FirstOrDefaultAsync(x => x.DriveFolderId == driveFolderId);

    public Task<DriveFolder?> GetByIdAsync(long id) =>
        _context.DriveFolders
            .FirstOrDefaultAsync(x => x.Id == id);

    public async Task<DriveFolder> CreateAsync(DriveFolder folder)
    {
        _context.DriveFolders.Add(folder);
        await _context.SaveChangesAsync();
        return folder;
    }

    public async Task<bool> DeleteAsync(long id) =>
        await _context.DriveFolders
            .Where(x => x.Id == id && !x.IsUsed)
            .ExecuteDeleteAsync() > 0;

    public async Task<bool> DeleteByIdAsync(long id) =>
        await _context.DriveFolders
            .Where(x => x.Id == id)
            .ExecuteDeleteAsync() > 0;

    public async Task<IReadOnlyList<DriveFolder>> GetUnusedOlderThanAsync(DateTime cutoffUtc) =>
        await _context.DriveFolders
            .Where(x => !x.IsUsed && x.CreatedAtUtc < cutoffUtc)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync();

    public async Task<bool> UpdateAsync(DriveFolder folder)
    {
        _context.DriveFolders.Update(folder);
        await _context.SaveChangesAsync();
        return true;
    }
}
