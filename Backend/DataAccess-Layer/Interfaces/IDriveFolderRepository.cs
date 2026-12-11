using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Interfaces;

public interface IDriveFolderRepository
{
    Task<DriveFolder?> GetByUploadIdAsync(string uploadId);
    Task<DriveFolder?> GetByDriveFolderIdAsync(string driveFolderId);
    Task<DriveFolder?> GetByIdAsync(long id);
    Task<DriveFolder> CreateAsync(DriveFolder folder);
    Task<bool> DeleteAsync(long id);
    Task<bool> DeleteByIdAsync(long id);
    Task<IReadOnlyList<DriveFolder>> GetUnusedOlderThanAsync(DateTime cutoffUtc);
    Task<bool> UpdateAsync(DriveFolder folder);
}
