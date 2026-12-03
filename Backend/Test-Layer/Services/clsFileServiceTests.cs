using Business_Layer.Constants;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsFileServiceTests
{
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveFolderRepository _driveFolderRepository;
    private readonly IFileRecordRepository _fileRecordRepository;
    private readonly IDriveService _driveService;
    private readonly clsFileSettings _settings;
    private readonly clsFileService _service;

    public clsFileServiceTests()
    {
        _assignmentRepository = Substitute.For<IAssignmentRepository>();
        _driveFolderRepository = Substitute.For<IDriveFolderRepository>();
        _fileRecordRepository = Substitute.For<IFileRecordRepository>();
        _driveService = Substitute.For<IDriveService>();
        _settings = new clsFileSettings();

        _assignmentRepository.CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.IsLeaderAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>())
            .Returns(Task.FromResult<string?>("Embedded Systems"));
        _assignmentRepository.IsEnrolledSubjectActiveAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetAssignmentFileForDownloadAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<FileDownloadContextDTO?>(NewDownloadContext()));
        _assignmentRepository.GetSubmissionAccessAsync(Arg.Any<long>())
            .Returns(Task.FromResult<SubmissionAccessDTO?>(NewSubmissionAccess()));
        _assignmentRepository.GetSubmissionFileAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<FileDownloadContextDTO?>(NewDownloadContext()));
        _assignmentRepository.IsAcceptedStudentAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult(true));

        _driveFolderRepository.GetByUploadIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(null));
        _driveFolderRepository.CreateAsync(Arg.Any<DriveFolder>())
            .Returns(call =>
            {
                var folder = call.Arg<DriveFolder>();
                folder.Id = 42;
                return Task.FromResult(folder);
            });
        _driveFolderRepository.DeleteAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _driveFolderRepository.DeleteByIdAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _driveFolderRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<DriveFolder>>(Array.Empty<DriveFolder>()));

        _driveService.EnsureFolderPathAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("drive-folder-1"));
        _driveService.UploadToFolderAsync(
                Arg.Any<IEnumerable<DriveUploadFile>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new DriveUploadResult
            {
                FolderId = "drive-folder-1",
                Files = new[] { NewMetadata() }
            }));
        _driveService.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _driveService.DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DriveDownloadResult?>(NewDownload()));

        _fileRecordRepository.AddAsync(Arg.Any<FileRecord>())
            .Returns(call => Task.FromResult(call.Arg<FileRecord>()));
        _fileRecordRepository.CountByFolderAsync(Arg.Any<long>())
            .Returns(Task.FromResult(1));
        _fileRecordRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));
        _fileRecordRepository.DeleteIfUnusedAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _fileRecordRepository.DeleteAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));

        _service = new clsFileService(
            _assignmentRepository,
            _driveFolderRepository,
            _fileRecordRepository,
            _driveService,
            Options.Create(_settings));
    }

    [Fact]
    public async Task UploadAsync_ReturnsFileTooLarge_WhenFileExceedsLimit()
    {
        var file = NewFile(
            "large.pdf",
            new FixedLengthStream(clsFileLimits.MaxFileSizeBytes + 1));

        var (result, uploaded) = await _service.UploadAsync(
            1,
            5,
            true,
            Guid.NewGuid().ToString(),
            file);

        Assert.False(result.Succeeded);
        Assert.Equal("FileTooLarge", result.ErrorCode);
        Assert.Null(uploaded);
        await _driveService.DidNotReceive().UploadToFolderAsync(
            Arg.Any<IEnumerable<DriveUploadFile>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_ReturnsUnsupportedFileType_ForExecutable()
    {
        var (result, uploaded) = await _service.UploadAsync(
            1,
            5,
            true,
            Guid.NewGuid().ToString(),
            NewFile("malware.exe"));

        Assert.False(result.Succeeded);
        Assert.Equal("UnsupportedFileType", result.ErrorCode);
        Assert.Null(uploaded);
    }

    [Fact]
    public async Task UploadAsync_ReturnsTooManyFiles_WhenFolderAlreadyHasTenFiles()
    {
        var uploadId = Guid.NewGuid().ToString();
        var folder = NewFolder(uploadId);
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(folder));
        _fileRecordRepository.CountByFolderAsync(folder.Id)
            .Returns(Task.FromResult(10));

        var (result, uploaded) = await _service.UploadAsync(1, 5, true, uploadId, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("TooManyFiles", result.ErrorCode);
        Assert.Null(uploaded);
        await _driveService.DidNotReceive().UploadToFolderAsync(
            Arg.Any<IEnumerable<DriveUploadFile>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_ReturnsUploadSubjectMismatch_WhenFolderBelongsToAnotherSubject()
    {
        var uploadId = Guid.NewGuid().ToString();
        var folder = NewFolder(uploadId);
        folder.EnrolledSubjectId = 2;
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(folder));

        var (result, uploaded) = await _service.UploadAsync(1, 5, true, uploadId, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("UploadSubjectMismatch", result.ErrorCode);
        Assert.Null(uploaded);
        await _driveService.DidNotReceive().UploadToFolderAsync(
            Arg.Any<IEnumerable<DriveUploadFile>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_CreatesFolder_OnFirstFile()
    {
        var uploadId = Guid.NewGuid().ToString();

        var (result, uploaded) = await _service.UploadAsync(1, 5, true, uploadId, NewFile());

        Assert.True(result.Succeeded);
        Assert.NotNull(uploaded);
        Assert.Equal(uploadId, uploaded!.UploadId);
        Assert.Equal("drive-folder-1", uploaded.DriveFolderId);
        Assert.Equal(1, uploaded.FileCount);

        await _driveFolderRepository.Received(1).CreateAsync(Arg.Is<DriveFolder>(
            folder => folder.UploadId == uploadId &&
                      folder.EnrolledSubjectId == 1 &&
                      folder.Purpose == FolderPurpose.AssignmentAttachment &&
                      !folder.IsUsed));
        await _driveService.Received(1).EnsureFolderPathAsync(
            Arg.Is<IReadOnlyList<string>>(path =>
                path.Count == 3 &&
                path[0] == "Embedded Systems" &&
                path[1] == "Assignments" &&
                path[2] == "pending-" + uploadId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_ReusesFolder_OnLaterFiles()
    {
        var uploadId = Guid.NewGuid().ToString();
        var folder = NewFolder(uploadId);
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(folder));

        await _service.UploadAsync(1, 5, true, uploadId, NewFile());
        await _service.UploadAsync(1, 5, true, uploadId, NewFile());

        await _driveFolderRepository.DidNotReceive().CreateAsync(Arg.Any<DriveFolder>());
        await _driveService.DidNotReceive().EnsureFolderPathAsync(
            Arg.Any<IReadOnlyList<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_ReturnsUploadFailed_AndDeletesFolderRow_WhenDriveUploadFails()
    {
        _driveService.UploadToFolderAsync(
                Arg.Any<IEnumerable<DriveUploadFile>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DriveUploadResult>(
                new InvalidOperationException("Drive is unavailable.")));

        var (result, uploaded) = await _service.UploadAsync(
            1,
            5,
            true,
            Guid.NewGuid().ToString(),
            NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("UploadFailed", result.ErrorCode);
        Assert.Null(uploaded);
        await _driveService.Received(1).DeleteAsync(
            "drive-folder-1",
            Arg.Any<CancellationToken>());
        await _driveFolderRepository.Received(1).DeleteAsync(42);
    }

    [Fact]
    public async Task UploadAsync_InsertsFileRecordWithUsedFalse()
    {
        FileRecord? captured = null;
        _fileRecordRepository.AddAsync(Arg.Do<FileRecord>(record => captured = record))
            .Returns(call => Task.FromResult(call.Arg<FileRecord>()));

        var (result, _) = await _service.UploadAsync(1, 5, true, Guid.NewGuid().ToString(), NewFile());

        Assert.True(result.Succeeded);
        Assert.NotNull(captured);
        Assert.False(captured!.Used);
    }

    [Fact]
    public async Task UploadAsync_UsesConfiguredMaxFilesPerFolder()
    {
        _settings.MaxFilesPerFolder = 2;
        var service = new clsFileService(
            _assignmentRepository,
            _driveFolderRepository,
            _fileRecordRepository,
            _driveService,
            Options.Create(_settings));

        var uploadId = Guid.NewGuid().ToString();
        var folder = NewFolder(uploadId);
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(folder));
        _fileRecordRepository.CountByFolderAsync(folder.Id)
            .Returns(Task.FromResult(2));

        var (result, uploaded) = await service.UploadAsync(1, 5, true, uploadId, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("TooManyFiles", result.ErrorCode);
        Assert.Null(uploaded);
    }

    [Fact]
    public async Task DeleteUnusedFilesAsync_DeletesUnusedFoldersOlderThanCutoffAndCallsDriveDelete()
    {
        var folder = NewFolder(Guid.NewGuid().ToString());
        folder.CreatedAtUtc = DateTime.UtcNow.AddMinutes(-20);
        _driveFolderRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<DriveFolder>>(new[] { folder }));

        await _service.DeleteUnusedFilesAsync();

        await _driveFolderRepository.Received(1).GetUnusedOlderThanAsync(Arg.Any<DateTime>());
        await _driveFolderRepository.Received(1).DeleteAsync(folder.Id);
        await _driveService.Received(1).DeleteAsync(folder.DriveFolderId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteUnusedFilesAsync_SkipsFolderWhoseDeleteAsyncReturnsFalse()
    {
        var folder = NewFolder(Guid.NewGuid().ToString());
        _driveFolderRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<DriveFolder>>(new[] { folder }));
        _driveFolderRepository.DeleteAsync(folder.Id).Returns(Task.FromResult(false));

        await _service.DeleteUnusedFilesAsync();

        await _driveService.DidNotReceive().DeleteAsync(folder.DriveFolderId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteUnusedFilesAsync_DeletesUnusedFilesOlderThanCutoffAndCallsDriveDelete()
    {
        var file = new FileRecord
        {
            Id = 7,
            DriveFileId = "drive-file-7",
            FileName = "old.pdf",
            MimeType = "application/pdf",
            SizeInBytes = 10,
            WebViewLink = "https://drive.example/old",
            UploadedAtUtc = DateTime.UtcNow.AddMinutes(-20),
            Used = false,
            DriveFolderId = 42
        };
        _fileRecordRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new[] { file }));

        await _service.DeleteUnusedFilesAsync();

        await _fileRecordRepository.Received(1).GetUnusedOlderThanAsync(Arg.Any<DateTime>());
        await _fileRecordRepository.Received(1).DeleteIfUnusedAsync(file.Id);
        await _driveService.Received(1).DeleteAsync(file.DriveFileId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteUnusedFilesAsync_SkipsUsedAndRecentFiles_WhenRepositoryReturnsOnlyUnusedOldFiles()
    {
        var oldUnused = new FileRecord
        {
            Id = 7,
            DriveFileId = "drive-file-7",
            FileName = "old.pdf",
            MimeType = "application/pdf",
            SizeInBytes = 10,
            WebViewLink = "https://drive.example/old",
            UploadedAtUtc = DateTime.UtcNow.AddMinutes(-20),
            Used = false,
            DriveFolderId = 42
        };
        _fileRecordRepository.GetUnusedOlderThanAsync(Arg.Any<DateTime>())
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new[] { oldUnused }));

        await _service.DeleteUnusedFilesAsync();

        await _fileRecordRepository.Received(1).DeleteIfUnusedAsync(oldUnused.Id);
        await _fileRecordRepository.DidNotReceive().DeleteIfUnusedAsync(Arg.Is<long>(id => id != oldUnused.Id));
        await _driveService.Received(1).DeleteAsync(oldUnused.DriveFileId, Arg.Any<CancellationToken>());
        await _driveService.DidNotReceive().DeleteAsync("drive-file-recent", Arg.Any<CancellationToken>());
        await _driveService.DidNotReceive().DeleteAsync("drive-file-used", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteUnusedFilesAsync_UsesConfiguredLifetimeForCutoff()
    {
        _settings.UnusedLifetimeMinutes = 30;
        var service = new clsFileService(
            _assignmentRepository,
            _driveFolderRepository,
            _fileRecordRepository,
            _driveService,
            Options.Create(_settings));

        DateTime? folderCutoff = null;
        DateTime? fileCutoff = null;
        _driveFolderRepository.GetUnusedOlderThanAsync(Arg.Do<DateTime>(cutoff => folderCutoff = cutoff))
            .Returns(Task.FromResult<IReadOnlyList<DriveFolder>>(Array.Empty<DriveFolder>()));
        _fileRecordRepository.GetUnusedOlderThanAsync(Arg.Do<DateTime>(cutoff => fileCutoff = cutoff))
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));

        var before = DateTime.UtcNow.AddMinutes(-30);
        await service.DeleteUnusedFilesAsync();
        var after = DateTime.UtcNow.AddMinutes(-30);

        Assert.NotNull(folderCutoff);
        Assert.NotNull(fileCutoff);
        Assert.InRange(folderCutoff!.Value, before.AddSeconds(-5), after.AddSeconds(5));
        Assert.InRange(fileCutoff!.Value, before.AddSeconds(-5), after.AddSeconds(5));
    }

    [Fact]
    public async Task AddToAssignmentAsync_ReturnsAssignmentNotFound()
    {
        _assignmentRepository.GetByIdAsync(99).Returns(Task.FromResult<Assignment?>(null));

        var (result, file) = await _service.AddToAssignmentAsync(99, 5, true, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task AddToAssignmentAsync_ReturnsNotAllowed()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, file) = await _service.AddToAssignmentAsync(10, 5, true, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task AddToAssignmentAsync_ReturnsSubjectNotFound_WhenSubjectIsSoftDeleted()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.IsEnrolledSubjectActiveAsync(1).Returns(Task.FromResult(false));

        var (result, file) = await _service.AddToAssignmentAsync(10, 5, true, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(file);
        await _driveService.DidNotReceive().UploadToFolderAsync(
            Arg.Any<IEnumerable<DriveUploadFile>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddToAssignmentAsync_ReturnsTooManyFiles()
    {
        var assignment = NewAssignment();
        assignment.DriveFolderId = 42;
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(assignment));
        _driveFolderRepository.GetByIdAsync(42).Returns(Task.FromResult<DriveFolder?>(NewFolder(Guid.NewGuid().ToString(), isUsed: true)));
        _fileRecordRepository.CountByFolderAsync(42).Returns(Task.FromResult(10));

        var (result, file) = await _service.AddToAssignmentAsync(10, 5, true, NewFile());

        Assert.False(result.Succeeded);
        Assert.Equal("TooManyFiles", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task AddToAssignmentAsync_CreatesFolder_WhenAssignmentHasNone()
    {
        var assignment = NewAssignment();
        assignment.DriveFolderId = null;
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.SetDriveFolderAsync(10, 42).Returns(Task.FromResult(true));

        var (result, file) = await _service.AddToAssignmentAsync(10, 5, true, NewFile());

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        await _driveFolderRepository.Received(1).CreateAsync(Arg.Is<DriveFolder>(
            folder => folder.IsUsed &&
                      folder.Purpose == FolderPurpose.AssignmentAttachment &&
                      folder.EnrolledSubjectId == 1 &&
                      folder.Name == "Assignment 1"));
        await _assignmentRepository.Received(1).SetDriveFolderAsync(10, 42);
    }

    [Fact]
    public async Task AddToAssignmentAsync_SucceedsForLeader_WhenLeaderIsAllowed()
    {
        var assignment = NewAssignment();
        assignment.DriveFolderId = 42;
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));
        _assignmentRepository.IsLeaderAsync(1, 5).Returns(Task.FromResult(true));
        _driveFolderRepository.GetByIdAsync(42)
            .Returns(Task.FromResult<DriveFolder?>(NewFolder(Guid.NewGuid().ToString(), isUsed: true)));
        _fileRecordRepository.CountByFolderAsync(42).Returns(Task.FromResult(1));

        var (result, file) = await _service.AddToAssignmentAsync(10, 5, false, NewFile());

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        await _assignmentRepository.Received(1).IsLeaderAsync(1, 5);
        await _assignmentRepository.DidNotReceive().CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task RemoveFromAssignmentAsync_ReturnsFileNotFound()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.GetFileAsync(10, 99).Returns(Task.FromResult<FileRecord?>(null));

        var (result, assignment) = await _service.RemoveFromAssignmentAsync(10, 5, true, 99);

        Assert.False(result.Succeeded);
        Assert.Equal("FileNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task RemoveFromAssignmentAsync_ReturnsSubjectNotFound_WhenSubjectIsSoftDeleted()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.IsEnrolledSubjectActiveAsync(1).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.RemoveFromAssignmentAsync(10, 5, true, 7);

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(assignment);
        await _driveService.DidNotReceive().DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveFromAssignmentAsync_DeletesDriveFileAndRow_OnSuccess()
    {
        var assignment = NewAssignment();
        var file = new FileRecord
        {
            Id = 7,
            DriveFileId = "drive-file-7",
            FileName = "file.pdf",
            MimeType = "application/pdf",
            SizeInBytes = 10,
            WebViewLink = "https://drive.example/file",
            UploadedAtUtc = DateTime.UtcNow,
            Used = true,
            DriveFolderId = 42
        };
        var response = new AssignmentResponseDTO { Id = 10, Files = new List<AssignmentFileResponseDTO>() };

        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.GetFileAsync(10, 7).Returns(Task.FromResult<FileRecord?>(file));
        _assignmentRepository.GetResponseByIdAsync(10).Returns(Task.FromResult<AssignmentResponseDTO?>(response));

        var (result, updated) = await _service.RemoveFromAssignmentAsync(10, 5, true, 7);

        Assert.True(result.Succeeded);
        Assert.Same(response, updated);
        await _driveService.Received(1).DeleteAsync("drive-file-7", Arg.Any<CancellationToken>());
        await _fileRecordRepository.Received(1).DeleteAsync(7);
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(0, 7, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsFileNotFound_WhenFileIsMissing()
    {
        _assignmentRepository.GetAssignmentFileForDownloadAsync(1, 99)
            .Returns(Task.FromResult<FileDownloadContextDTO?>(null));

        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(1, 99, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("FileNotFound", result.ErrorCode);
        Assert.Null(file);
        await _driveService.DidNotReceive().DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsNotAllowed_WhenStudentIsNotAccepted()
    {
        _assignmentRepository.IsAcceptedStudentAsync(1, 5).Returns(Task.FromResult(false));

        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(1, 7, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(file);
        await _driveService.DidNotReceive().DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsFile_ForAcceptedStudent()
    {
        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(1, 7, 5, false);

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        Assert.Equal(new byte[] { 9, 8, 7 }, file!.Content);
        Assert.Equal("file.pdf", file.FileName);
        Assert.Equal("application/pdf", file.MimeType);
        await _assignmentRepository.Received(1).IsAcceptedStudentAsync(1, 5);
        await _assignmentRepository.DidNotReceive().CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsFile_ForSubjectDoctor()
    {
        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(1, 7, 5, true);

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        await _assignmentRepository.Received(1).CanDoctorCreateAsync(1, 5);
        await _assignmentRepository.DidNotReceive().IsAcceptedStudentAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task DownloadAssignmentAttachmentAsync_ReturnsNotAllowed_WhenDoctorIsNotMember()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, file) = await _service.DownloadAssignmentAttachmentAsync(1, 7, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var (result, file) = await _service.DownloadSubmissionFileAsync(0, 7, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsSubmissionNotFound_WhenSubmissionIsMissing()
    {
        _assignmentRepository.GetSubmissionAccessAsync(501)
            .Returns(Task.FromResult<SubmissionAccessDTO?>(null));

        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("SubmissionNotFound", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsNotAllowed_WhenDoctorIsNotMember()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(file);
        await _assignmentRepository.DidNotReceive()
            .GetSubmissionFileAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsNotAllowed_WhenStudentIsNotTheSubmitter()
    {
        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 6, false);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(file);
        await _driveService.DidNotReceive().DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsFile_ForSubmittingStudent()
    {
        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, false);

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        await _assignmentRepository.DidNotReceive().CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsFile_ForSubjectDoctor()
    {
        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 9, true);

        Assert.True(result.Succeeded);
        Assert.NotNull(file);
        await _assignmentRepository.Received(1).CanDoctorCreateAsync(1, 9);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsFileNotFound_WhenFileIsNotInSubmission()
    {
        _assignmentRepository.GetSubmissionFileAsync(501, 7)
            .Returns(Task.FromResult<FileDownloadContextDTO?>(null));

        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("FileNotFound", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsDownloadFailed_WhenDriveThrows()
    {
        _driveService.DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DriveDownloadResult?>(
                new InvalidOperationException("Drive is unavailable.")));

        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("DownloadFailed", result.ErrorCode);
        Assert.Null(file);
    }

    [Fact]
    public async Task DownloadSubmissionFileAsync_ReturnsFileNotFound_WhenDriveReturnsNull()
    {
        _driveService.DownloadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DriveDownloadResult?>(null));

        var (result, file) = await _service.DownloadSubmissionFileAsync(501, 7, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("FileNotFound", result.ErrorCode);
        Assert.Null(file);
    }

    private static DriveDownloadResult NewDownload() => new()
    {
        Content = new byte[] { 9, 8, 7 },
        FileName = "file.pdf",
        MimeType = "application/pdf"
    };

    private static FileDownloadContextDTO NewDownloadContext() => new()
    {
        FileId = 7,
        DriveFileId = "drive-file-7",
        FileName = "file.pdf",
        MimeType = "application/pdf",
        EnrolledSubjectId = 1
    };

    private static SubmissionAccessDTO NewSubmissionAccess() => new()
    {
        SubmissionId = 501,
        StudentId = 5,
        EnrolledSubjectId = 1
    };

    private static DriveUploadFile NewFile(string name = "file.pdf", Stream? content = null) => new()
    {
        FileName = name,
        MimeType = "application/pdf",
        Content = content ?? new MemoryStream(new byte[] { 1, 2, 3 })
    };

    private static DriveFileMetadata NewMetadata() => new()
    {
        DriveFileId = "drive-file-1",
        FileName = "file.pdf",
        MimeType = "application/pdf",
        SizeInBytes = 3,
        WebViewLink = "https://drive.example/file-1",
        UploadedAtUtc = DateTime.UtcNow
    };

    private static DriveFolder NewFolder(string uploadId, bool isUsed = false) => new()
    {
        Id = 42,
        UploadId = uploadId,
        DriveFolderId = "drive-folder-1",
        EnrolledSubjectId = 1,
        Purpose = FolderPurpose.AssignmentAttachment,
        IsUsed = isUsed,
        CreatedAtUtc = DateTime.UtcNow
    };

    private static Assignment NewAssignment() => new()
    {
        Id = 10,
        SubjectOwnerId = 1,
        Name = "Assignment 1",
        SubmissionType = SubmissionType.File,
        MaxGrade = 10m,
        DeadlineUtc = DateTime.UtcNow.AddDays(1),
        CreatedAtUtc = DateTime.UtcNow
    };

    private sealed class FixedLengthStream : Stream
    {
        private readonly long _length;

        public FixedLengthStream(long length)
        {
            _length = length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => _length;
        public override long Position { get; set; }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => 0;

        public override long Seek(long offset, SeekOrigin origin) => 0;

        public override void SetLength(long value)
        {
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
        }
    }
}
