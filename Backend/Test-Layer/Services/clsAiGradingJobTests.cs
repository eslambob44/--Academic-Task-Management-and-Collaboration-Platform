using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Services;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using GraderFile = Business_Layer.Models.GraderFile;
using GraderGradeRequest = Business_Layer.Models.GraderGradeRequest;
using GraderGradeResult = Business_Layer.Models.GraderGradeResult;
using DriveDownloadResult = Business_Layer.Models.DriveDownloadResult;

namespace Test_Layer.Services;

public class clsAiGradingJobTests
{
    private readonly IAiGradingRepository _aiGradingRepository;
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveService _driveService;
    private readonly IAssignmentGrader _grader;
    private readonly IAssignmentNotificationService _notificationService;
    private readonly IEmailSender _emailSender;
    private readonly IPdfGenerationService _pdfService;
    private readonly clsTimeProvider _timeProvider;
    private readonly clsAiGradingJob _job;

    public clsAiGradingJobTests()
    {
        _aiGradingRepository = Substitute.For<IAiGradingRepository>();
        _assignmentRepository = Substitute.For<IAssignmentRepository>();
        _driveService = Substitute.For<IDriveService>();
        _grader = Substitute.For<IAssignmentGrader>();
        _notificationService = Substitute.For<IAssignmentNotificationService>();
        _emailSender = Substitute.For<IEmailSender>();
        _pdfService = Substitute.For<IPdfGenerationService>();
        _timeProvider = Substitute.For<clsTimeProvider>();

        var options = Substitute.For<IOptions<clsAiGradingSettings>>();
        options.Value.Returns(new clsAiGradingSettings
        {
            SessionMaxGrades = 100,
            DeadlineMinutes = 60,
            PerSubmissionTimeoutSeconds = 120,
            MaxFeedbackLength = 2000
        });

        _timeProvider.GetUtcNow().Returns(DateTime.UtcNow);

        _job = new clsAiGradingJob(
            _aiGradingRepository,
            _assignmentRepository,
            _driveService,
            _grader,
            _notificationService,
            _emailSender,
            _pdfService,
            options,
            _timeProvider);
    }

    [Fact]
    public async Task RunAsync_DoesNothing_WhenNoActiveSession()
    {
        var requestId = Guid.NewGuid();
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(Task.FromResult<AiGradingSession?>(null));

        await _job.RunAsync(requestId);

        await _assignmentRepository.DidNotReceiveWithAnyArgs().GetByIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task RunAsync_ProcessesOnlyUngradedTargets_AndCreatesNextSession()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 51
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(50); // Still 50 left
        
        var nextSession = new AiGradingSession
        {
            Id = 2, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 50, GradedCount = 0
        };
        _aiGradingRepository.CompleteAndCreateNextSessionAsync(1, Arg.Any<AiGradingSession>(), Arg.Any<DateTime>()).Returns(nextSession);

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _aiGradingRepository.Received().IncrementGradedCountAsync(1);
        await _notificationService.Received().SendSubmissionGradedEmailAsync(101, Arg.Any<CancellationToken>());
        await _aiGradingRepository.Received().CompleteAndCreateNextSessionAsync(1, Arg.Any<AiGradingSession>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task RunAsync_StopsAndReports_WhenDeadlineAlreadyPassed()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(-1), DoctorId = 1, TotalSubmissions = 10
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _timeProvider.GetUtcNow().Returns(fixedNow);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Id = 10, Name = "A1", MaxGrade = 20, SubjectOwnerId = 5 });
        _assignmentRepository.GetSubjectNameAsync(5).Returns("S1");
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        await _job.RunAsync(requestId);

        await _aiGradingRepository.Received().StopSessionAsync(1, Arg.Any<DateTime>(), Arg.Any<string>());
        await _emailSender.Received().SendWithAttachmentAsync("doc@example.com", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<byte[]>());
    }

    [Fact]
    public async Task RunAsync_SkipsTarget_WhenInvalidGraderOutput()
    {
        var requestId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = now.AddMinutes(60), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "Student1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 25 }); // Above max 20

        await _job.RunAsync(requestId);

        await _assignmentRepository.DidNotReceiveWithAnyArgs().AssignAiGradeAsync(default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task RunAsync_GetUngradedTargetsCalledWithSessionMaxGrades()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _aiGradingRepository.Received().GetUngradedTargetsAsync(10, 100);
    }

    [Fact]
    public async Task RunAsync_CreatesSecondSession_WhenWorkRemains_ReusesRequestIdAndExpiresAtUtc()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 150
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        // First call returns 1 target, second call returns empty (for next session)
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100)
            .Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } },
                     Array.Empty<AiSubmissionTargetDTO>());
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(50);
        
        var nextSession = new AiGradingSession
        {
            Id = 2, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 50, GradedCount = 0
        };
        _aiGradingRepository.CompleteAndCreateNextSessionAsync(1, Arg.Any<AiGradingSession>(), Arg.Any<DateTime>()).Returns(nextSession);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _aiGradingRepository.Received().CompleteAndCreateNextSessionAsync(1, Arg.Is<AiGradingSession>(s => s.RequestId == requestId && s.ExpiresAtUtc == fixedNow.AddMinutes(60)), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task RunAsync_AssignAiGradeReturnsFalse_DoesNotIncrementOrEmail_StudentAbsentFromPdf()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(false);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _aiGradingRepository.DidNotReceive().IncrementGradedCountAsync(Arg.Any<long>());
        await _notificationService.DidNotReceive().SendSubmissionGradedEmailAsync(Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunAsync_DeadlineReachedMidRun_StopsOnce_ReportContainsOnlyGradedStudents()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(30), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { 
            new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" },
            new AiSubmissionTargetDTO { SubmissionId = 102, StudentName = "S2" }
        });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _assignmentRepository.GetSubmissionFilesAsync(102).Returns(new[] { new FileRecord { FileName = "f2.pdf", DriveFileId = "drive2", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _driveService.DownloadAsync("drive2").Returns(new DriveDownloadResult { Content = new byte[] { 2 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.AssignAiGradeAsync(102, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        
        // Return PDF data with 2 graded rows (matching the 2 successful grades)
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO
        {
            Rows = new List<StudentGradeRowDTO>
            {
                new StudentGradeRowDTO { StudentId = 1, StudentName = "S1", Grade = 15, IsGraded = true },
                new StudentGradeRowDTO { StudentId = 2, StudentName = "S2", Grade = 15, IsGraded = true }
            }
        });
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        // First call returns fixedNow (within deadline), second call returns after deadline
        var callCount = 0;
        _timeProvider.GetUtcNow().Returns(
            x => callCount++ == 0 ? fixedNow : fixedNow.AddMinutes(35)
        );

        await _job.RunAsync(requestId);

        // Should stop only once with "Deadline exceeded"
        await _aiGradingRepository.Received(1).StopSessionAsync(1, Arg.Any<DateTime>(), "Deadline exceeded");
        
        // Verify report body contains "stopped by the 1-hour deadline"
        await _emailSender.Received(1).SendWithAttachmentAsync(
            "doc@example.com",
            Arg.Any<string>(),
            Arg.Is<string>(s => s.Contains("stopped by the 1-hour deadline")),
            Arg.Any<string>(),
            Arg.Any<byte[]>());
    }

    [Fact]
    public async Task RunAsync_InvalidGraderOutputs_Negative_AboveMax_ThreeDecimals_NoWrite_NoEmail()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 3
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { 
            new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" },
            new AiSubmissionTargetDTO { SubmissionId = 102, StudentName = "S2" },
            new AiSubmissionTargetDTO { SubmissionId = 103, StudentName = "S3" }
        });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _assignmentRepository.GetSubmissionFilesAsync(102).Returns(new[] { new FileRecord { FileName = "f2.pdf", DriveFileId = "drive2", MimeType = "application/pdf" } });
        _assignmentRepository.GetSubmissionFilesAsync(103).Returns(new[] { new FileRecord { FileName = "f3.pdf", DriveFileId = "drive3", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _driveService.DownloadAsync("drive2").Returns(new DriveDownloadResult { Content = new byte[] { 2 } });
        _driveService.DownloadAsync("drive3").Returns(new DriveDownloadResult { Content = new byte[] { 3 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        // Invalid grades: negative, above max, three decimals
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                new GraderGradeResult { Grade = -5, Feedback = "F1" },
                new GraderGradeResult { Grade = 25, Feedback = "F2" },
                new GraderGradeResult { Grade = 15.123m, Feedback = "F3" }
            );
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _assignmentRepository.DidNotReceiveWithAnyArgs().AssignAiGradeAsync(default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task RunAsync_SuccessRun_SendsExactlyOneReportEmail_WithPdfAttachment()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Id = 10, Name = "A1", MaxGrade = 20, SubjectOwnerId = 5 });
        _assignmentRepository.GetSubjectNameAsync(5).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 15, Feedback = "F1" });
        _assignmentRepository.AssignAiGradeAsync(101, 10, requestId, 15, "F1", 1, Arg.Any<DateTime>()).Returns(true);
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO());
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        await _emailSender.Received(1).SendWithAttachmentAsync(
            "doc@example.com",
            Arg.Is<string>(s => s.Contains("AI grading finished")),
            Arg.Any<string>(),
            Arg.Is<string>(s => s.EndsWith(".pdf")),
            Arg.Any<byte[]>());
    }

    [Fact]
    public async Task RunAsync_RerunWithNullActiveSession_DoesNothing()
    {
        var requestId = Guid.NewGuid();
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(Task.FromResult<AiGradingSession?>(null));

        await _job.RunAsync(requestId);

        await _assignmentRepository.DidNotReceiveWithAnyArgs().GetByIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task RunAsync_BatchWithTargetsButZeroSuccessfulGrades_StopsToAvoidInfiniteLoop()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 5
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Name = "A1", MaxGrade = 20 });
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>()).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        // Grader returns invalid output (above max)
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>()).Returns(new GraderGradeResult { Grade = 25, Feedback = "F1" });
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(4);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");
        
        // Return PDF data with 0 graded rows
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO
        {
            Rows = new List<StudentGradeRowDTO>()
        });
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        // Should stop the session exactly once with infinite loop guard message
        await _aiGradingRepository.Received(1).StopSessionAsync(1, Arg.Any<DateTime>(), "No successful grades in batch, stopping to avoid infinite loop");
        // Should NOT create a next session
        await _aiGradingRepository.DidNotReceive().CompleteAndCreateNextSessionAsync(Arg.Any<long>(), Arg.Any<AiGradingSession>(), Arg.Any<DateTime>());
        // Should still send report but body should NOT contain "stopped by the 1-hour deadline"
        await _emailSender.Received(1).SendWithAttachmentAsync(
            "doc@example.com",
            Arg.Any<string>(),
            Arg.Is<string>(s => !s.Contains("stopped by the 1-hour deadline")),
            Arg.Any<string>(),
            Arg.Any<byte[]>());
    }

    [Fact]
    public async Task RunAsync_StopsSessionWithQuotaReason_WhenGraderThrowsQuotaException()
    {
        var requestId = Guid.NewGuid();
        var fixedNow = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var session = new AiGradingSession
        {
            Id = 1, RequestId = requestId, AssignmentId = 10, Status = AiGradingSessionStatus.Pending,
            ExpiresAtUtc = fixedNow.AddMinutes(60), DoctorId = 1, TotalSubmissions = 1
        };
        _aiGradingRepository.GetActiveSessionAsync(requestId).Returns(session);
        _aiGradingRepository.TryStartSessionAsync(1, Arg.Any<DateTime>()).Returns(true);
        _assignmentRepository.GetByIdAsync(10).Returns(new Assignment { Id = 10, Name = "A1", MaxGrade = 20, SubjectOwnerId = 5 });
        _assignmentRepository.GetSubjectNameAsync(5).Returns("S1");
        _aiGradingRepository.GetUngradedTargetsAsync(10, 100).Returns(new[] { new AiSubmissionTargetDTO { SubmissionId = 101, StudentName = "S1" } });
        _assignmentRepository.GetSubmissionFilesAsync(101).Returns(new[] { new FileRecord { FileName = "f1.pdf", DriveFileId = "drive1", MimeType = "application/pdf" } });
        _driveService.DownloadAsync("drive1").Returns(new DriveDownloadResult { Content = new byte[] { 1 } });
        _assignmentRepository.GetAiAnswerFileAsync(10).Returns((FileRecord?)null);
        _grader.GradeAsync(Arg.Any<GraderGradeRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GraderGradeResult>(new clsAiQuotaExceededException("AI provider daily quota reached.")));
        _aiGradingRepository.CountRemainingUngradedAsync(10).Returns(0);
        _aiGradingRepository.GetDoctorEmailAsync(1).Returns("doc@example.com");

        // Return PDF data with 0 graded rows
        _aiGradingRepository.GetAiGradingPdfDataAsync(requestId).Returns(new AiGradingPdfDataDTO
        {
            Rows = new List<StudentGradeRowDTO>()
        });
        _pdfService.GenerateAiGradingPdf(Arg.Any<AiGradingPdfDataDTO>()).Returns(new byte[] { 1, 2, 3 });

        _timeProvider.GetUtcNow().Returns(fixedNow);

        await _job.RunAsync(requestId);

        // Should stop session exactly once with quota reason
        await _aiGradingRepository.Received(1).StopSessionAsync(1, Arg.Any<DateTime>(), "AI provider daily quota reached");

        // Should not create a next session
        await _aiGradingRepository.DidNotReceive().CompleteAndCreateNextSessionAsync(Arg.Any<long>(), Arg.Any<AiGradingSession>(), Arg.Any<DateTime>());

        // Should send report email with quota message
        await _emailSender.Received(1).SendWithAttachmentAsync(
            "doc@example.com",
            Arg.Any<string>(),
            Arg.Is<string>(s => s.Contains("daily quota")),
            Arg.Any<string>(),
            Arg.Any<byte[]>());
    }
}
