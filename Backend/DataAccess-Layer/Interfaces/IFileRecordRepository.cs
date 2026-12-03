using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Interfaces;

public interface IFileRecordRepository
{
    Task<FileRecord> AddAsync(FileRecord fileRecord);
    Task<int> CountByFolderAsync(long driveFolderId);
    Task<FileRecord?> GetByIdAsync(long id);
    Task<IReadOnlyList<FileRecord>> GetUnusedOlderThanAsync(DateTime cutoffUtc);
    Task<bool> DeleteIfUnusedAsync(long id);
    Task<bool> DeleteAsync(long id);
}
