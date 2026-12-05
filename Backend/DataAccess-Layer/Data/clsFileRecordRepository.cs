using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsFileRecordRepository : IFileRecordRepository
{
    private readonly ApplicationDbContext _context;

    public clsFileRecordRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<FileRecord> AddAsync(FileRecord fileRecord)
    {
        _context.FileRecords.Add(fileRecord);
        await _context.SaveChangesAsync();
        return fileRecord;
    }

    public Task<int> CountByFolderAsync(long driveFolderId) =>
        _context.FileRecords
            .CountAsync(x => x.DriveFolderId == driveFolderId);

    public Task<FileRecord?> GetByIdAsync(long id) =>
        _context.FileRecords.FirstOrDefaultAsync(x => x.Id == id);

    public async Task<IReadOnlyList<FileRecord>> GetByFolderAsync(long driveFolderId) =>
        await _context.FileRecords
            .Where(x => x.DriveFolderId == driveFolderId)
            .OrderBy(x => x.Id)
            .ToListAsync();

    public async Task<IReadOnlyList<FileRecord>> GetUnusedOlderThanAsync(DateTime cutoffUtc) =>
        await _context.FileRecords
            .Where(x => !x.Used && x.UploadedAtUtc < cutoffUtc)
            .OrderBy(x => x.UploadedAtUtc)
            .ToListAsync();

    public async Task<bool> DeleteIfUnusedAsync(long id) =>
        await _context.FileRecords
            .Where(x => x.Id == id && !x.Used)
            .ExecuteDeleteAsync() > 0;

    public async Task<bool> DeleteAsync(long id) =>
        await _context.FileRecords
            .Where(x => x.Id == id)
            .ExecuteDeleteAsync() > 0;

    public async Task UpdateRangeAsync(IReadOnlyList<FileRecord> files)
    {
        _context.FileRecords.UpdateRange(files);
        await _context.SaveChangesAsync();
    }
}
