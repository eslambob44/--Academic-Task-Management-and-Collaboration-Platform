using Business_Layer.Constants;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services;

public class clsFileService : IFileService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".pdf",
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".txt", ".zip"
    };

    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveFolderRepository _driveFolderRepository;
    private readonly IFileRecordRepository _fileRecordRepository;
    private readonly IDriveService _driveService;
    private readonly clsFileSettings _settings;

    public clsFileService(
        IAssignmentRepository assignmentRepository,
        IDriveFolderRepository driveFolderRepository,
        IFileRecordRepository fileRecordRepository,
        IDriveService driveService,
        IOptions<clsFileSettings> settings)
    {
        _assignmentRepository = assignmentRepository;
        _driveFolderRepository = driveFolderRepository;
        _fileRecordRepository = fileRecordRepository;
        _driveService = driveService;
        _settings = settings.Value;
    }

    public async Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        string uploadId,
        DriveUploadFile file,
        CancellationToken cancellationToken = default)
    {
        if (enrolledSubjectId <= 0 || actorProfileId <= 0)
        {
            return Failure("InvalidRequest", "A valid subject and user profile are required.");
        }

        if (string.IsNullOrWhiteSpace(uploadId) || !Guid.TryParse(uploadId.Trim(), out _))
        {
            return Failure("InvalidRequest", "A valid upload ID is required.");
        }

        if (file is null || string.IsNullOrWhiteSpace(file.FileName) ||
            file.Content is null || !file.Content.CanRead)
        {
            return Failure("InvalidRequest", "A valid file is required.");
        }

        if (!file.Content.CanSeek)
        {
            return Failure("InvalidRequest", "The file size could not be determined.");
        }

        if (file.Content.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return Failure("FileTooLarge", "The file exceeds the 25 MB limit.");
        }

        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return Failure("UnsupportedFileType", "This file type is not allowed.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(enrolledSubjectId, actorProfileId);

        if (!allowed)
        {
            return Failure("NotAllowed", "You are not allowed to upload files for this subject.");
        }

        var subjectName = await _assignmentRepository.GetSubjectNameAsync(enrolledSubjectId);
        if (subjectName is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var normalizedUploadId = uploadId.Trim();
        var folder = await _driveFolderRepository.GetByUploadIdAsync(normalizedUploadId);
        var isFirstFile = folder is null;
        var maxFilesPerFolder = GetMaxFilesPerFolder();

        if (folder is null)
        {
            try
            {
                var driveFolderId = await _driveService.EnsureFolderPathAsync(
                    new[] { subjectName, "Assignments", "pending-" + normalizedUploadId },
                    cancellationToken);

                folder = await _driveFolderRepository.CreateAsync(new DriveFolder
                {
                    UploadId = normalizedUploadId,
                    DriveFolderId = driveFolderId,
                    EnrolledSubjectId = enrolledSubjectId,
                    Purpose = FolderPurpose.AssignmentAttachment,
                    Name = null,
                    IsUsed = false,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
            catch (Exception)
            {
                return Failure("UploadFailed", "The upload folder could not be created.");
            }
        }
        else
        {
            if (folder.EnrolledSubjectId != enrolledSubjectId)
            {
                return Failure("UploadSubjectMismatch", "This upload belongs to another subject.");
            }

            if (folder.Purpose != FolderPurpose.AssignmentAttachment)
            {
                return Failure("InvalidRequest", "This upload is not for assignment attachments.");
            }

            if (folder.IsUsed)
            {
                return Failure("UploadAlreadyUsed", "This upload has already been used.");
            }

            if (await _fileRecordRepository.CountByFolderAsync(folder.Id) >= maxFilesPerFolder)
            {
                return Failure("TooManyFiles", $"An upload can contain at most {maxFilesPerFolder} files.");
            }
        }

        DriveUploadResult upload;
        try
        {
            upload = await _driveService.UploadToFolderAsync(
                new[] { file },
                folder.DriveFolderId,
                cancellationToken);
        }
        catch (Exception)
        {
            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        var metadata = upload.Files.FirstOrDefault();
        if (metadata is null)
        {
            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        FileRecord fileRecord;
        try
        {
            fileRecord = await _fileRecordRepository.AddAsync(new FileRecord
            {
                DriveFileId = metadata.DriveFileId,
                FileName = metadata.FileName,
                MimeType = metadata.MimeType,
                SizeInBytes = metadata.SizeInBytes,
                WebViewLink = metadata.WebViewLink,
                UploadedAtUtc = metadata.UploadedAtUtc,
                Used = false,
                DriveFolderId = folder.Id
            });
        }
        catch (Exception)
        {
            try
            {
                await _driveService.DeleteAsync(metadata.DriveFileId, cancellationToken);
            }
            catch (Exception)
            {
            }

            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        var fileCount = await _fileRecordRepository.CountByFolderAsync(folder.Id);

        return (OperationResult.Success(), new FileUploadResponseDTO
        {
            UploadId = folder.UploadId,
            DriveFolderId = folder.DriveFolderId,
            FileId = fileRecord.Id,
            FileName = fileRecord.FileName,
            SizeInBytes = fileRecord.SizeInBytes,
            WebViewLink = fileRecord.WebViewLink,
            FileCount = fileCount
        });
    }

    public async Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadForAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        string uploadId,
        DriveUploadFile file,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return Failure("InvalidRequest", "A valid assignment and user profile are required.");
        }

        if (string.IsNullOrWhiteSpace(uploadId) || !Guid.TryParse(uploadId.Trim(), out _))
        {
            return Failure("InvalidRequest", "A valid upload ID is required.");
        }

        if (file is null || string.IsNullOrWhiteSpace(file.FileName) ||
            file.Content is null || !file.Content.CanRead)
        {
            return Failure("InvalidRequest", "A valid file is required.");
        }

        if (!file.Content.CanSeek)
        {
            return Failure("InvalidRequest", "The file size could not be determined.");
        }

        if (file.Content.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return Failure("FileTooLarge", "The file exceeds the 25 MB limit.");
        }

        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return Failure("UnsupportedFileType", "This file type is not allowed.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return Failure("AssignmentNotFound", "The assignment could not be found.");
        }

        if (assignment.IsDeleted)
        {
            return Failure("AssignmentNotFound", "The assignment could not be found.");
        }

        var enrolledSubjectId = assignment.SubjectOwnerId;

        // For students: check they have an accepted enrollment in this subject
        if (!isDoctor)
        {
            if (!await _assignmentRepository.IsAcceptedStudentAsync(enrolledSubjectId, actorProfileId))
            {
                return Failure("NotAllowed", "You are not enrolled in this subject.");
            }
        }
        else
        {
            // For doctors: check they can create assignments in this subject
            if (!await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId))
            {
                return Failure("NotAllowed", "You are not allowed to upload files for this subject.");
            }
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(enrolledSubjectId))
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var subjectName = await _assignmentRepository.GetSubjectNameAsync(enrolledSubjectId);
        if (subjectName is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var normalizedUploadId = uploadId.Trim();
        var folder = await _driveFolderRepository.GetByUploadIdAsync(normalizedUploadId);
        var isFirstFile = folder is null;
        var maxFilesPerFolder = GetMaxFilesPerFolder();

        if (folder is null)
        {
            try
            {
                var driveFolderId = await _driveService.EnsureFolderPathAsync(
                    new[] { subjectName, "Assignments", assignment.Name, "submissions", "pending-" + normalizedUploadId },
                    cancellationToken);

                folder = await _driveFolderRepository.CreateAsync(new DriveFolder
                {
                    UploadId = normalizedUploadId,
                    DriveFolderId = driveFolderId,
                    EnrolledSubjectId = enrolledSubjectId,
                    Purpose = FolderPurpose.AssignmentAttachment,
                    Name = "pending-" + normalizedUploadId,
                    IsUsed = false,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
            catch (Exception)
            {
                return Failure("UploadFailed", "The upload folder could not be created.");
            }
        }
        else
        {
            if (folder.EnrolledSubjectId != enrolledSubjectId)
            {
                return Failure("UploadSubjectMismatch", "This upload belongs to another subject.");
            }

            if (folder.Purpose != FolderPurpose.AssignmentAttachment)
            {
                return Failure("InvalidRequest", "This upload is not for assignment attachments.");
            }

            if (folder.IsUsed)
            {
                return Failure("UploadAlreadyUsed", "This upload has already been used.");
            }

            if (await _fileRecordRepository.CountByFolderAsync(folder.Id) >= maxFilesPerFolder)
            {
                return Failure("TooManyFiles", $"An upload can contain at most {maxFilesPerFolder} files.");
            }
        }

        DriveUploadResult upload;
        try
        {
            upload = await _driveService.UploadToFolderAsync(
                new[] { file },
                folder.DriveFolderId,
                cancellationToken);
        }
        catch (Exception)
        {
            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        var metadata = upload.Files.FirstOrDefault();
        if (metadata is null)
        {
            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        FileRecord fileRecord;
        try
        {
            fileRecord = await _fileRecordRepository.AddAsync(new FileRecord
            {
                DriveFileId = metadata.DriveFileId,
                FileName = metadata.FileName,
                MimeType = metadata.MimeType,
                SizeInBytes = metadata.SizeInBytes,
                WebViewLink = metadata.WebViewLink,
                UploadedAtUtc = metadata.UploadedAtUtc,
                Used = false,
                DriveFolderId = folder.Id
            });
        }
        catch (Exception)
        {
            try
            {
                await _driveService.DeleteAsync(metadata.DriveFileId, cancellationToken);
            }
            catch (Exception)
            {
            }

            await CleanupFirstFileAsync(folder, isFirstFile, cancellationToken);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        var fileCount = await _fileRecordRepository.CountByFolderAsync(folder.Id);

        return (OperationResult.Success(), new FileUploadResponseDTO
        {
            UploadId = folder.UploadId,
            DriveFolderId = folder.DriveFolderId,
            FileId = fileRecord.Id,
            FileName = fileRecord.FileName,
            SizeInBytes = fileRecord.SizeInBytes,
            WebViewLink = fileRecord.WebViewLink,
            FileCount = fileCount
        });
    }

    public async Task DeleteUnusedFilesAsync(CancellationToken cancellationToken = default)
    {
        var lifetime = _settings.UnusedLifetimeMinutes > 0 ? _settings.UnusedLifetimeMinutes : 15;
        var cutoff = DateTime.UtcNow.AddMinutes(-lifetime);

        var folders = await _driveFolderRepository.GetUnusedOlderThanAsync(cutoff);
        foreach (var folder in folders)
        {
            if (!await _driveFolderRepository.DeleteAsync(folder.Id)) continue;
            try { await _driveService.DeleteAsync(folder.DriveFolderId, cancellationToken); } catch { }
        }

        var files = await _fileRecordRepository.GetUnusedOlderThanAsync(cutoff);
        foreach (var file in files)
        {
            if (!await _fileRecordRepository.DeleteIfUnusedAsync(file.Id)) continue;
            try { await _driveService.DeleteAsync(file.DriveFileId, cancellationToken); } catch { }
        }
    }

    public async Task<(OperationResult Result, AssignmentFileResponseDTO? File)> AddToAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        DriveUploadFile file,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid assignment and user profile are required."), null);
        }

        if (file is null || string.IsNullOrWhiteSpace(file.FileName) ||
            file.Content is null || !file.Content.CanRead)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid file is required."), null);
        }

        if (!file.Content.CanSeek)
        {
            return (OperationResult.Failed("InvalidRequest", "The file size could not be determined."), null);
        }

        if (file.Content.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return (OperationResult.Failed("FileTooLarge", "The file exceeds the 25 MB limit."), null);
        }

        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return (OperationResult.Failed("UnsupportedFileType", "This file type is not allowed."), null);
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(assignment.SubjectOwnerId, actorProfileId);

        if (!allowed)
        {
            return (OperationResult.Failed("NotAllowed", "You are not allowed to edit this assignment."), null);
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(assignment.SubjectOwnerId))
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."), null);
        }

        var maxFilesPerFolder = GetMaxFilesPerFolder();
        DriveFolder? folder;
        var createdFolder = false;

        if (assignment.DriveFolderId is null)
        {
            var subjectName = await _assignmentRepository.GetSubjectNameAsync(assignment.SubjectOwnerId);
            if (subjectName is null)
            {
                return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."), null);
            }

            try
            {
                var driveFolderId = await _driveService.EnsureFolderPathAsync(
                    new[] { subjectName, "Assignments", assignment.Name },
                    cancellationToken);

                folder = await _driveFolderRepository.CreateAsync(new DriveFolder
                {
                    UploadId = Guid.NewGuid().ToString(),
                    DriveFolderId = driveFolderId,
                    EnrolledSubjectId = assignment.SubjectOwnerId,
                    Purpose = FolderPurpose.AssignmentAttachment,
                    Name = assignment.Name,
                    IsUsed = true,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
            catch (Exception)
            {
                return (OperationResult.Failed("UploadFailed", "The file could not be uploaded."), null);
            }

            try
            {
                await _assignmentRepository.SetDriveFolderAsync(assignment.Id, folder.Id);
            }
            catch (Exception)
            {
                await CleanupCreatedFolderAsync(folder);
                return (OperationResult.Failed("UploadFailed", "The file could not be uploaded."), null);
            }

            createdFolder = true;
        }
        else
        {
            folder = await _driveFolderRepository.GetByIdAsync(assignment.DriveFolderId.Value);
            if (folder is null || folder.Purpose != FolderPurpose.AssignmentAttachment)
            {
                return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);
            }
        }

        if (await _fileRecordRepository.CountByFolderAsync(folder.Id) >= maxFilesPerFolder)
        {
            return (OperationResult.Failed("TooManyFiles", $"An assignment can contain at most {maxFilesPerFolder} files."), null);
        }

        DriveUploadResult upload;
        try
        {
            upload = await _driveService.UploadToFolderAsync(
                new[] { file },
                folder.DriveFolderId,
                cancellationToken);
        }
        catch (Exception)
        {
            await CleanupCreatedFolderForAssignmentAsync(assignment.Id, folder, createdFolder);
            return (OperationResult.Failed("UploadFailed", "The file could not be uploaded."), null);
        }

        var metadata = upload.Files.FirstOrDefault();
        if (metadata is null)
        {
            await CleanupCreatedFolderForAssignmentAsync(assignment.Id, folder, createdFolder);
            return (OperationResult.Failed("UploadFailed", "The file could not be uploaded."), null);
        }

        FileRecord fileRecord;
        try
        {
            fileRecord = await _fileRecordRepository.AddAsync(new FileRecord
            {
                DriveFileId = metadata.DriveFileId,
                FileName = metadata.FileName,
                MimeType = metadata.MimeType,
                SizeInBytes = metadata.SizeInBytes,
                WebViewLink = metadata.WebViewLink,
                UploadedAtUtc = metadata.UploadedAtUtc,
                Used = false,
                DriveFolderId = folder.Id
            });
        }
        catch (Exception)
        {
            try
            {
                await _driveService.DeleteAsync(metadata.DriveFileId, cancellationToken);
            }
            catch (Exception)
            {
            }

            await CleanupCreatedFolderForAssignmentAsync(assignment.Id, folder, createdFolder);
            return (OperationResult.Failed("UploadFailed", "The file could not be uploaded."), null);
        }

        return (OperationResult.Success(), new AssignmentFileResponseDTO
        {
            FileId = fileRecord.Id,
            FileName = fileRecord.FileName,
            SizeInBytes = fileRecord.SizeInBytes,
            WebViewLink = fileRecord.WebViewLink
        });
    }

    public async Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadAiGradingPreferenceFileAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        DriveUploadFile file,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return Failure("InvalidRequest", "A valid assignment and user profile are required.");
        }

        if (file is null || string.IsNullOrWhiteSpace(file.FileName) ||
            file.Content is null || !file.Content.CanRead)
        {
            return Failure("InvalidRequest", "A valid file is required.");
        }

        if (!file.Content.CanSeek)
        {
            return Failure("InvalidRequest", "The file size could not be determined.");
        }

        if (file.Content.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return Failure("FileTooLarge", "The file exceeds the 25 MB limit.");
        }

        // Restrict to allowed extensions for model answer files
        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".txt", ".md"
        };
        if (!allowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return Failure("UnsupportedFileType", "Only PDF, DOC, DOCX, TXT, and MD files are allowed for model answers.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null || assignment.IsDeleted)
        {
            return Failure("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId))
        {
            return Failure("NotAllowed", "You are not allowed to upload files for this assignment.");
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(assignment.SubjectOwnerId))
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var subjectName = await _assignmentRepository.GetSubjectNameAsync(assignment.SubjectOwnerId);
        if (subjectName is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        // Ensure Drive folder path: SubjectName/Assignments/AssignmentName/Preferences/
        var maxFilesPerFolder = GetMaxFilesPerFolder();
        DriveFolder? folder;
        var createdFolder = false;

        try
        {
            var driveFolderId = await _driveService.EnsureFolderPathAsync(
                new[] { subjectName, "Assignments", assignment.Name, "Preferences" },
                cancellationToken);

            folder = await _driveFolderRepository.GetByDriveFolderIdAsync(driveFolderId);
            if (folder is null)
            {
                folder = await _driveFolderRepository.CreateAsync(new DriveFolder
                {
                    UploadId = Guid.NewGuid().ToString(),
                    DriveFolderId = driveFolderId,
                    EnrolledSubjectId = assignment.SubjectOwnerId,
                    Purpose = FolderPurpose.AssignmentAttachment,
                    Name = "Preferences",
                    IsUsed = true,
                    CreatedAtUtc = DateTime.UtcNow
                });
                createdFolder = true;
            }
        }
        catch (Exception)
        {
            return Failure("UploadFailed", "The upload folder could not be created.");
        }

        if (await _fileRecordRepository.CountByFolderAsync(folder.Id) >= maxFilesPerFolder)
        {
            return Failure("TooManyFiles", $"The preferences folder can contain at most {maxFilesPerFolder} files.");
        }

        DriveUploadResult upload;
        try
        {
            upload = await _driveService.UploadToFolderAsync(
                new[] { file },
                folder.DriveFolderId,
                cancellationToken);
        }
        catch (Exception)
        {
            await CleanupCreatedFolderForAssignmentAsync(assignmentId, folder, createdFolder);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        var metadata = upload.Files.FirstOrDefault();
        if (metadata is null)
        {
            await CleanupCreatedFolderForAssignmentAsync(assignmentId, folder, createdFolder);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        FileRecord fileRecord;
        try
        {
            fileRecord = await _fileRecordRepository.AddAsync(new FileRecord
            {
                DriveFileId = metadata.DriveFileId,
                FileName = metadata.FileName,
                MimeType = metadata.MimeType,
                SizeInBytes = metadata.SizeInBytes,
                WebViewLink = metadata.WebViewLink,
                UploadedAtUtc = metadata.UploadedAtUtc,
                Used = false,
                DriveFolderId = folder.Id
            });
        }
        catch (Exception)
        {
            try
            {
                await _driveService.DeleteAsync(metadata.DriveFileId, cancellationToken);
            }
            catch (Exception)
            {
            }

            await CleanupCreatedFolderForAssignmentAsync(assignmentId, folder, createdFolder);
            return Failure("UploadFailed", "The file could not be uploaded.");
        }

        return (OperationResult.Success(), new FileUploadResponseDTO
        {
            UploadId = folder.UploadId,
            DriveFolderId = folder.DriveFolderId,
            FileId = fileRecord.Id,
            FileName = fileRecord.FileName,
            SizeInBytes = fileRecord.SizeInBytes,
            WebViewLink = fileRecord.WebViewLink,
            FileCount = await _fileRecordRepository.CountByFolderAsync(folder.Id)
        });
    }

    public async Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> RemoveFromAssignmentAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        long fileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0 || fileId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid assignment and user profile are required."), null);
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(assignment.SubjectOwnerId, actorProfileId);

        if (!allowed)
        {
            return (OperationResult.Failed("NotAllowed", "You are not allowed to edit this assignment."), null);
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(assignment.SubjectOwnerId))
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."), null);
        }

        var file = await _assignmentRepository.GetFileAsync(assignmentId, fileId);
        if (file is null)
        {
            return (OperationResult.Failed("FileNotFound", "The file could not be found."), null);
        }

        try
        {
            await _driveService.DeleteAsync(file.DriveFileId, cancellationToken);
        }
        catch (Exception)
        {
            return (OperationResult.Failed("UploadFailed", "The file could not be removed."), null);
        }

        await _fileRecordRepository.DeleteAsync(fileId);

        var updated = await _assignmentRepository.GetResponseByIdAsync(assignmentId);
        return updated is null
            ? (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null)
            : (OperationResult.Success(), updated);
    }

    public async Task<(OperationResult Result, DriveDownloadResult? File)> DownloadAssignmentAttachmentAsync(
        long enrolledSubjectId,
        long fileId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default)
    {
        if (enrolledSubjectId <= 0 || fileId <= 0 || actorProfileId <= 0)
        {
            return FailureDownload(
                "InvalidRequest",
                "A valid subject, file and user profile are required.");
        }

        var context = await _assignmentRepository.GetAssignmentFileForDownloadAsync(
            enrolledSubjectId,
            fileId);
        if (context is null)
        {
            return FailureDownload("FileNotFound", "The file could not be found.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId)
            : await _assignmentRepository.IsAcceptedStudentAsync(enrolledSubjectId, actorProfileId);

        return allowed
            ? await DownloadFileAsync(context, cancellationToken)
            : FailureDownload("NotAllowed", "You are not allowed to download this file.");
    }

    public async Task<(OperationResult Result, DriveDownloadResult? File)> DownloadSubmissionFileAsync(
        long submissionId,
        long fileId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default)
    {
        if (submissionId <= 0 || fileId <= 0 || actorProfileId <= 0)
        {
            return FailureDownload(
                "InvalidRequest",
                "A valid submission, file and user profile are required.");
        }

        var access = await _assignmentRepository.GetSubmissionAccessAsync(submissionId);
        if (access is null)
        {
            return FailureDownload("SubmissionNotFound", "The submission could not be found.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(access.EnrolledSubjectId, actorProfileId)
            : access.StudentId == actorProfileId;

        if (!allowed)
        {
            return FailureDownload("NotAllowed", "You are not allowed to download this file.");
        }

        var context = await _assignmentRepository.GetSubmissionFileAsync(submissionId, fileId);
        if (context is null)
        {
            return FailureDownload("FileNotFound", "The file could not be found.");
        }

        return await DownloadFileAsync(context, cancellationToken);
    }

    public async Task<(OperationResult Result, DriveDownloadResult? File)> DownloadFileByIdAsync(
        long fileId,
        CancellationToken cancellationToken = default)
    {
        if (fileId <= 0)
        {
            return FailureDownload(
                "InvalidRequest",
                "A valid file ID is required.");
        }

        var fileRecord = await _fileRecordRepository.GetByIdAsync(fileId);
        if (fileRecord is null)
        {
            return FailureDownload("FileNotFound", "The file could not be found.");
        }

        DriveDownloadResult? downloaded;
        try
        {
            downloaded = await _driveService.DownloadAsync(fileRecord.DriveFileId, cancellationToken);
        }
        catch (Exception)
        {
            return FailureDownload("DownloadFailed", "The file could not be downloaded.");
        }

        return downloaded is null
            ? FailureDownload("FileNotFound", "The file could not be found in storage.")
            : (OperationResult.Success(), downloaded);
    }

    public async Task<(OperationResult Result, DriveDownloadResult? File)> DownloadAiGradingPreferenceFileAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorId <= 0)
        {
            return FailureDownload("InvalidRequest", "A valid assignment and user profile are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null || assignment.IsDeleted)
        {
            return FailureDownload("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId))
        {
            return FailureDownload("NotAllowed", "You are not allowed to download this file.");
        }

        var preference = await _assignmentRepository.GetByAssignmentIdAsync(assignmentId);
        if (preference is null || preference.ModelAnswerFileId is null || preference.ModelAnswerFile is null)
        {
            return FailureDownload("NotFound", "No model answer file found.");
        }

        var fileRecord = preference.ModelAnswerFile;

        DriveDownloadResult? downloaded;
        try
        {
            downloaded = await _driveService.DownloadAsync(fileRecord.DriveFileId, cancellationToken);
        }
        catch (Exception)
        {
            return FailureDownload("DownloadFailed", "The file could not be downloaded.");
        }

        return downloaded is null
            ? FailureDownload("FileNotFound", "The file could not be found in storage.")
            : (OperationResult.Success(), new DriveDownloadResult
            {
                Content = downloaded.Content,
                FileName = fileRecord.FileName,
                MimeType = fileRecord.MimeType
            });
    }

    private async Task<(OperationResult Result, DriveDownloadResult? File)> DownloadFileAsync(
        FileDownloadContextDTO context,
        CancellationToken cancellationToken)
    {
        DriveDownloadResult? downloaded;
        try
        {
            downloaded = await _driveService.DownloadAsync(context.DriveFileId, cancellationToken);
        }
        catch (Exception)
        {
            return FailureDownload("DownloadFailed", "The file could not be downloaded.");
        }

        return downloaded is null
            ? FailureDownload("FileNotFound", "The file could not be found.")
            : (OperationResult.Success(), downloaded);
    }

    private async Task CleanupFirstFileAsync(
        DriveFolder folder,
        bool isFirstFile,
        CancellationToken cancellationToken)
    {
        if (!isFirstFile)
        {
            return;
        }

        try
        {
            await _driveService.DeleteAsync(folder.DriveFolderId, cancellationToken);
        }
        catch (Exception)
        {
        }

        try
        {
            await _driveFolderRepository.DeleteAsync(folder.Id);
        }
        catch (Exception)
        {
        }
    }

    private async Task CleanupCreatedFolderForAssignmentAsync(
        long assignmentId,
        DriveFolder folder,
        bool createdFolder)
    {
        if (!createdFolder)
        {
            return;
        }

        try
        {
            await _assignmentRepository.SetDriveFolderAsync(assignmentId, null);
        }
        catch (Exception)
        {
            return;
        }

        await CleanupCreatedFolderAsync(folder);
    }

    private async Task CleanupCreatedFolderAsync(DriveFolder folder)
    {
        try
        {
            await _driveService.DeleteAsync(folder.DriveFolderId, CancellationToken.None);
        }
        catch (Exception)
        {
            return;
        }

        try
        {
            await _driveFolderRepository.DeleteByIdAsync(folder.Id);
        }
        catch (Exception)
        {
        }
    }

    private int GetMaxFilesPerFolder() =>
        _settings.MaxFilesPerFolder > 0 ? _settings.MaxFilesPerFolder : 10;

    private static (OperationResult Result, FileUploadResponseDTO? File) Failure(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, DriveDownloadResult? File) FailureDownload(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);
}
