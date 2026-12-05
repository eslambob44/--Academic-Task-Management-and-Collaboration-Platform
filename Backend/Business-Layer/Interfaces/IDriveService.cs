using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IDriveService
{
    Task<DriveUploadResult> UploadAsync(IEnumerable<DriveUploadFile> files, string folderName, CancellationToken cancellationToken = default);
    Task<DriveUploadResult> UploadToFolderAsync(IEnumerable<DriveUploadFile> files, string folderId, CancellationToken cancellationToken = default);
    Task<DriveDownloadResult?> DownloadAsync(string driveFileId, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string driveFileId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DriveFileMetadata>> ListFilesInFolderAsync(string folderId, CancellationToken cancellationToken = default);
    Task<string> EnsureFolderPathAsync(IReadOnlyList<string> folderPath, CancellationToken cancellationToken = default);
    Task<bool> RenameAsync(string driveFileId, string newName, CancellationToken cancellationToken = default);
    Task<bool> MoveFolderAsync(string folderId, string newParentId, string newName, CancellationToken cancellationToken = default);
}
