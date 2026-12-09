using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using Hangfire.Common;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsAiGradingServiceTests
{
    private readonly IAiGradingRepository _aiGradingRepository;
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveService _driveService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IFileService _fileService;
    private readonly clsAiGradingService _service;

    public clsAiGradingServiceTests()
    {
        _aiGradingRepository = Substitute.For<IAiGradingRepository>();
        _assignmentRepository = Substitute.For<IAssignmentRepository>();
        _driveService = Substitute.For<IDriveService>();
        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();
        _fileService = Substitute.For<IFileService>();

        var options = Substitute.For<IOptions<clsAiGradingSettings>>();
        options.Value.Returns(new clsAiGradingSettings 
        { 
            InstructionsMaxLength = 2000,
            DeadlineMinutes = 60,
            StaleGraceMinutes = 10,
            SessionMaxGrades = 100,
            PerSubmissionTimeoutSeconds = 120,
            MaxFeedbackLength = 2000
        });

        var timeProvider = Substitute.For<clsTimeProvider>();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        timeProvider.GetUtcNow().Returns(fixedNow);

        // Default IsEnrolledSubjectActiveAsync to true so existing tests work
        _assignmentRepository.IsEnrolledSubjectActiveAsync(Arg.Any<long>()).Returns(true);

        _service = new clsAiGradingService(
            _assignmentRepository,
            _driveService,
            _backgroundJobClient,
            _aiGradingRepository,
            _fileService,
            options,
            timeProvider);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var (result, _) = await _service.RequestGradingAsync(0, 1, null, null);
        Assert.Equal("InvalidRequest", result.ErrorCode);

        (result, _) = await _service.RequestGradingAsync(1, 0, null, null);
        Assert.Equal("InvalidRequest", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsAssignmentNotFound_WhenAssignmentMissing()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(Task.FromResult<DataAccess_Layer.Entities.Assignment?>(null));

        var (result, _) = await _service.RequestGradingAsync(1, 1, null, null);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsNotAllowed_WhenDoctorNotAllowed()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(false);

        var (result, _) = await _service.RequestGradingAsync(1, 1, null, null);
        Assert.Equal("NotAllowed", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsInvalidRequest_WhenInstructionsTooLong()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);

        var (result, _) = await _service.RequestGradingAsync(1, 1, new string('a', 2001), null);
        Assert.Equal("InvalidRequest", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsNothingToGrade_WhenNoUngradedSubmissions()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(0);

        var (result, _) = await _service.RequestGradingAsync(1, 1, null, null);
        Assert.Equal("NothingToGrade", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsAiGradingInProgress_WhenLockCannotBeClaimed()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>()).Returns((false, null));

        var (result, _) = await _service.RequestGradingAsync(1, 1, null, null);
        Assert.Equal("AiGradingInProgress", result.ErrorCode);
        
        // Verify no job was enqueued
        var enqueuedJobs = _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .ToList();
        Assert.Empty(enqueuedJobs);
    }

    [Fact]
    public async Task RequestGradingAsync_Succeeds_AndEnqueuesJob()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(true);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));

        var (result, message) = await _service.RequestGradingAsync(1, 1, "  trim me  ", null);

        Assert.True(result.Succeeded);
        Assert.Equal("When grading finish , we will send you an email", message);
        await _assignmentRepository.Received().SetAiInstructionsAsync(1, "trim me");
        
        // Verify a job was enqueued
        var enqueuedJobs = _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .ToList();
        Assert.Single(enqueuedJobs);
    }

    [Fact]
    public async Task RequestGradingAsync_ClearsInstructions_WhenOmitted()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));

        await _service.RequestGradingAsync(1, 1, null, null);

        await _assignmentRepository.Received().SetAiInstructionsAsync(1, null);
    }

    [Fact]
    public async Task RequestGradingAsync_IdenticalAnswerKey_DoesNotCallDeleteOrSave()
    {
        var assignment = new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 };
        var existingFile = new DataAccess_Layer.Entities.FileRecord { DriveFileId = "drive1" };
        var answerFile = new DriveUploadFile 
        { 
            FileName = "test.pdf", 
            MimeType = "application/pdf", 
            Content = new MemoryStream(new byte[] { 1, 2, 3 }) 
        };

        _assignmentRepository.GetByIdAsync(1).Returns(assignment);
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(true);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns(existingFile);
        _driveService.DownloadAsync("drive1", Arg.Any<CancellationToken>())
            .Returns(new DriveDownloadResult { Content = new byte[] { 1, 2, 3 } });

        await _service.RequestGradingAsync(1, 1, null, answerFile);

        await _fileService.DidNotReceive().DeleteAiAnswerFileAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
        await _fileService.DidNotReceive().SaveAiAnswerFileAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestGradingAsync_DifferentAnswerKey_DeletesThenSaves()
    {
        var assignment = new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 };
        var existingFile = new DataAccess_Layer.Entities.FileRecord { DriveFileId = "drive1" };
        var answerFile = new DriveUploadFile 
        { 
            FileName = "test.pdf", 
            MimeType = "application/pdf", 
            Content = new MemoryStream(new byte[] { 4, 5, 6 }) 
        };

        _assignmentRepository.GetByIdAsync(1).Returns(assignment);
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(true);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns(existingFile);
        _driveService.DownloadAsync("drive1", Arg.Any<CancellationToken>())
            .Returns(new DriveDownloadResult { Content = new byte[] { 1, 2, 3 } });
        _fileService.DeleteAiAnswerFileAsync(1, 1, Arg.Any<CancellationToken>())
            .Returns(OperationResult.Success());
        _fileService.SaveAiAnswerFileAsync(1, 1, Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>())
            .Returns((OperationResult.Success(), new AssignmentFileResponseDTO()));

        await _service.RequestGradingAsync(1, 1, null, answerFile);

        await _fileService.Received().DeleteAiAnswerFileAsync(1, 1, Arg.Any<CancellationToken>());
        await _fileService.Received().SaveAiAnswerFileAsync(1, 1, Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestGradingAsync_AnswerFileSaveFailure_StopsSessionAndReturnsFailure()
    {
        var assignment = new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 };
        var answerFile = new DriveUploadFile 
        { 
            FileName = "test.pdf", 
            MimeType = "application/pdf", 
            Content = new MemoryStream(new byte[] { 1, 2, 3 }) 
        };

        _assignmentRepository.GetByIdAsync(1).Returns(assignment);
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(true);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns((FileRecord?)null);
        _fileService.SaveAiAnswerFileAsync(1, 1, Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>())
            .Returns((OperationResult.Failed("UnsupportedFileType", "File type not supported"), null));

        var (result, message) = await _service.RequestGradingAsync(1, 1, null, answerFile);

        Assert.False(result.Succeeded);
        // The service wraps the error code from the file service
        Assert.Equal("UnsupportedFileType", result.ErrorCode);
        await _aiGradingRepository.Received().StopSessionAsync(Arg.Any<long>(), Arg.Any<DateTime>(), Arg.Any<string>());
        
        // Verify no job was enqueued
        var enqueuedJobs = _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .ToList();
        Assert.Empty(enqueuedJobs);
    }

    [Fact]
    public async Task RequestGradingAsync_InstructionSaveFailure_StopsSessionAndReturnsFailure()
    {
        var assignment = new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 };
        var answerFile = new DriveUploadFile 
        { 
            FileName = "test.pdf", 
            MimeType = "application/pdf", 
            Content = new MemoryStream(new byte[] { 1, 2, 3 }) 
        };

        _assignmentRepository.GetByIdAsync(1).Returns(assignment);
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(false);
        _fileService.SaveAiAnswerFileAsync(1, 1, Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>())
            .Returns((OperationResult.Success(), new AssignmentFileResponseDTO()));

        var (result, message) = await _service.RequestGradingAsync(1, 1, "instructions", answerFile);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadFailed", result.ErrorCode);
        await _aiGradingRepository.Received().StopSessionAsync(Arg.Any<long>(), Arg.Any<DateTime>(), Arg.Any<string>());
        
        // Verify no job was enqueued
        var enqueuedJobs = _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .ToList();
        Assert.Empty(enqueuedJobs);
    }

    [Fact]
    public async Task GetDraftAsync_ReturnsInstructionsAndBase64()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.GetAiGradingDraftAsync(1).Returns(new AiGradingDraftDTO
        {
            Instructions = "inst",
            AnswerFile = new AiAnswerFileDTO 
            { 
                FileId = 50,
                FileName = "test.pdf",
                MimeType = "application/pdf",
                SizeInBytes = 100,
                WebViewLink = "http://example.com",
                ContentBase64 = ""
            }
        });
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns(new DataAccess_Layer.Entities.FileRecord { DriveFileId = "drive1" });
        _driveService.DownloadAsync("drive1", Arg.Any<CancellationToken>()).Returns(new DriveDownloadResult { Content = new byte[] { 1, 2, 3 } });

        var (result, draft) = await _service.GetDraftAsync(1, 1);

        Assert.True(result.Succeeded);
        Assert.Equal("inst", draft!.Instructions);
        Assert.Equal(Convert.ToBase64String(new byte[] { 1, 2, 3 }), draft.AnswerFile!.ContentBase64);
    }

    [Fact]
    public async Task GetDraftAsync_ReturnsDownloadFailed_OnDriveError()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.GetAiGradingDraftAsync(1).Returns(new AiGradingDraftDTO
        {
            AnswerFile = new AiAnswerFileDTO 
            { 
                FileId = 50,
                FileName = "test.pdf",
                MimeType = "application/pdf",
                SizeInBytes = 100,
                WebViewLink = "http://example.com",
                ContentBase64 = ""
            }
        });
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns(new DataAccess_Layer.Entities.FileRecord { DriveFileId = "drive1" });
        _driveService.DownloadAsync("drive1", Arg.Any<CancellationToken>()).Returns(Task.FromException<DriveDownloadResult?>(new Exception()));

        var (result, _) = await _service.GetDraftAsync(1, 1);

        Assert.Equal("DownloadFailed", result.ErrorCode);
    }

    [Fact]
    public async Task GetDraftAsync_ReturnsAssignmentNotFound_WhenDraftIsNull()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.GetAiGradingDraftAsync(1).Returns((AiGradingDraftDTO?)null);

        var (result, _) = await _service.GetDraftAsync(1, 1);

        Assert.Equal("AssignmentNotFound", result.ErrorCode);
    }

    [Fact]
    public async Task RequestGradingAsync_ReturnsAssignmentNotFound_WhenSubjectInactive()
    {
        _assignmentRepository.GetByIdAsync(1).Returns(new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 });
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        // Override default to return false for inactive subject
        _assignmentRepository.IsEnrolledSubjectActiveAsync(10).Returns(false);

        var (result, _) = await _service.RequestGradingAsync(1, 1, null, null);

        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        await _aiGradingRepository.DidNotReceive().TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>());
    }

    [Fact]
    public async Task RequestGradingAsync_DifferentAnswerKey_DeletesThenSaves_StreamRewound()
    {
        var assignment = new DataAccess_Layer.Entities.Assignment { SubjectOwnerId = 10 };
        var existingFile = new DataAccess_Layer.Entities.FileRecord { DriveFileId = "drive1" };
        var answerFile = new DriveUploadFile 
        { 
            FileName = "test.pdf", 
            MimeType = "application/pdf", 
            Content = new MemoryStream(new byte[] { 4, 5, 6 }) 
        };

        _assignmentRepository.GetByIdAsync(1).Returns(assignment);
        _assignmentRepository.CanDoctorCreateAsync(10, 1).Returns(true);
        _assignmentRepository.CountUngradedSubmissionsAsync(1).Returns(5);
        _assignmentRepository.SetAiInstructionsAsync(1, Arg.Any<string>()).Returns(true);
        _aiGradingRepository.TryCreateSessionAsync(Arg.Any<DataAccess_Layer.Entities.AiGradingSession>())
            .Returns(call => (true, (DataAccess_Layer.Entities.AiGradingSession)call.Args()[0]));
        _assignmentRepository.GetAiAnswerFileAsync(1).Returns(existingFile);
        _driveService.DownloadAsync("drive1", Arg.Any<CancellationToken>())
            .Returns(new DriveDownloadResult { Content = new byte[] { 1, 2, 3 } });
        _fileService.DeleteAiAnswerFileAsync(1, 1, Arg.Any<CancellationToken>())
            .Returns(OperationResult.Success());
        _fileService.SaveAiAnswerFileAsync(1, 1, Arg.Any<DriveUploadFile>(), Arg.Any<CancellationToken>())
            .Returns((OperationResult.Success(), new AssignmentFileResponseDTO()));

        await _service.RequestGradingAsync(1, 1, null, answerFile);

        await _fileService.Received().DeleteAiAnswerFileAsync(1, 1, Arg.Any<CancellationToken>());
        // Assert that the stream position is 0 when passed to SaveAiAnswerFileAsync
        await _fileService.Received().SaveAiAnswerFileAsync(
            1, 1, 
            Arg.Is<DriveUploadFile>(f => f.Content.Position == 0), 
            Arg.Any<CancellationToken>());
    }
}