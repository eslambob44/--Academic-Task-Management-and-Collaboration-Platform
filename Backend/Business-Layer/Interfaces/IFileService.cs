using Business_Layer.Models;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IFileService
{
    Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        string uploadId,
        DriveUploadFile file,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadForAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        string uploadId,
        DriveUploadFile file,
        CancellationToken cancellationToken = default);

    Task DeleteUnusedFilesAsync(CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentFileResponseDTO? File)> AddToAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        DriveUploadFile file,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> RemoveFromAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        long fileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, DriveDownloadResult? File)> DownloadAssignmentAttachmentAsync(
        long enrolledSubjectId,
        long fileId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, DriveDownloadResult? File)> DownloadSubmissionFileAsync(
        long submissionId,
        long fileId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadAiGradingPreferenceFileAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        DriveUploadFile file,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, DriveDownloadResult? File)> DownloadFileByIdAsync(
        long fileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, DriveDownloadResult? File)> DownloadAiGradingPreferenceFileAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default);
}
