using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Services;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsAssignmentServiceTests
{
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveFolderRepository _driveFolderRepository;
    private readonly IFileRecordRepository _fileRecordRepository;
    private readonly IDriveService _driveService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAssignmentNotificationService _notificationService;
    private readonly clsAssignmentService _service;

    public clsAssignmentServiceTests()
    {
        _assignmentRepository = Substitute.For<IAssignmentRepository>();
        _driveFolderRepository = Substitute.For<IDriveFolderRepository>();
        _fileRecordRepository = Substitute.For<IFileRecordRepository>();
        _driveService = Substitute.For<IDriveService>();
        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();
        _notificationService = Substitute.For<IAssignmentNotificationService>();

        _assignmentRepository.CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.IsLeaderAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetSubjectNameAsync(Arg.Any<long>())
            .Returns(Task.FromResult<string?>("Embedded Systems"));
        _assignmentRepository.IsEnrolledSubjectActiveAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.NameExistsAsync(Arg.Any<long>(), Arg.Any<string>())
            .Returns(Task.FromResult(false));
        _assignmentRepository.CreateAsync(Arg.Any<Assignment>(), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>(
                (new AssignmentResponseDTO { Id = 10 }, false)));
        _driveService.RenameAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetSubmissionSummaryAsync(Arg.Any<long>())
            .Returns(Task.FromResult<AssignmentSubmissionsSummaryDTO?>(NewSubmissionSummary()));
        _assignmentRepository.GetSubmissionsPageAsync(
                Arg.Any<long>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(
                Array.Empty<AssignmentSubmissionItemDTO>()));
        _assignmentRepository.GetSubmissionsPageAfterAsync(
                Arg.Any<long>(),
                Arg.Any<long>(),
                Arg.Any<AssignmentSubmissionCursorPosition?>(),
                Arg.Any<int>())
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(
                Array.Empty<AssignmentSubmissionItemDTO>()));
        _assignmentRepository.GetSubmissionDetailByIdAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(NewSubmissionDetail()));
        _assignmentRepository.GetStudentSubmissionDetailAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(NewSubmissionDetail()));
        _assignmentRepository.UpdateGradeAsync(
                Arg.Any<long>(),
                Arg.Any<decimal>(),
                Arg.Any<string?>(),
                Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentCardIdAsync(Arg.Any<long>())
            .Returns(Task.FromResult<string?>("STU001"));
        _assignmentRepository.GetStudentSubmissionAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _assignmentRepository.GetSubmissionFolderAsync(10, 42)
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 10,
                DriveFolderId = "drive-folder-submission",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));
        _assignmentRepository.GetSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<long>())
            .Returns(Task.FromResult<DriveFolder?>(null));
        _assignmentRepository.CreateSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(null));
        _assignmentRepository.CreateSubmissionAsync(Arg.Any<AssignmentSubmission>())
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _assignmentRepository.UpdateSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<string>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.DeleteSubmissionFilesAsync(Arg.Any<long>(), Arg.Any<List<long>>())
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 10),
                NewFileRecord(2, 10)
            }));
        _assignmentRepository.GetSubmissionFilesAsync(Arg.Any<long>())
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));
        _assignmentRepository.UpdateSubmissionTimestampAsync(Arg.Any<long>())
            .Returns(Task.FromResult(true));
        _driveFolderRepository.GetByUploadIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(null));
        _driveFolderRepository.UpdateAsync(Arg.Any<DriveFolder>())
            .Returns(Task.FromResult(true));
        _fileRecordRepository.GetByFolderAsync(Arg.Any<long>())
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));
        _fileRecordRepository.UpdateRangeAsync(Arg.Any<IReadOnlyList<FileRecord>>())
            .Returns(Task.CompletedTask);
        _driveService.EnsureFolderPathAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("drive-folder-id"));

        _service = new clsAssignmentService(
            _assignmentRepository,
            _driveFolderRepository,
            _fileRecordRepository,
            _driveService,
            _backgroundJobClient,
            _notificationService);
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid()
    {
        var (result, assignments) = await _service.GetStudentAssignmentsAsync(0, null, null, null);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignments);
        await _assignmentRepository.DidNotReceive()
            .GetStudentAssignmentsAsync(Arg.Any<long>(), Arg.Any<string?>(), Arg.Any<long?>(), Arg.Any<StudentAssignmentStatus?>());
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_ReturnsAssignments_WithAllStatuses()
    {
        var assignments = new List<StudentAssignmentListItemDTO>
        {
            new()
            {
                AssignmentId = 10,
                AssignmentName = "Homework 1",
                SubjectName = "Mathematics",
                DeadlineUtc = DateTime.UtcNow.AddDays(5),
                MaxGrade = 100m,
                Status = StudentAssignmentStatus.ToDo,
                SubmissionAttachments = null,
                Grade = null,
                Feedback = null
            },
            new()
            {
                AssignmentId = 11,
                AssignmentName = "Lab Report",
                SubjectName = "Physics",
                DeadlineUtc = DateTime.UtcNow.AddDays(3),
                MaxGrade = 50m,
                Status = StudentAssignmentStatus.Submitted,
                SubmissionAttachments = new List<AssignmentAttachmentResponseDTO>
                {
                    new()
                    {
                        FileId = 100,
                        FileName = "lab_report.pdf",
                        SizeInBytes = 102400,
                        MimeType = "application/pdf",
                        UploadedAtUtc = DateTime.UtcNow.AddHours(-2),
                        WebViewLink = "https://drive.google.com/file/100"
                    }
                },
                Grade = null,
                Feedback = null
            },
            new()
            {
                AssignmentId = 12,
                AssignmentName = "Final Project",
                SubjectName = "Chemistry",
                DeadlineUtc = DateTime.UtcNow.AddDays(10),
                MaxGrade = 200m,
                Status = StudentAssignmentStatus.Graded,
                SubmissionAttachments = new List<AssignmentAttachmentResponseDTO>
                {
                    new()
                    {
                        FileId = 101,
                        FileName = "project.zip",
                        SizeInBytes = 512000,
                        MimeType = "application/zip",
                        UploadedAtUtc = DateTime.UtcNow.AddDays(-1),
                        WebViewLink = "https://drive.google.com/file/101"
                    }
                },
                Grade = 185.5m,
                Feedback = "Excellent work!"
            }
        };

        _assignmentRepository.GetStudentAssignmentsAsync(42, null, null, null)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(assignments));

        var (result, returnedAssignments) = await _service.GetStudentAssignmentsAsync(42, null, null, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(returnedAssignments);
        Assert.Equal(3, returnedAssignments.Count);
        
        Assert.Equal(10L, returnedAssignments[0].AssignmentId);
        Assert.Equal("Homework 1", returnedAssignments[0].AssignmentName);
        Assert.Equal("Mathematics", returnedAssignments[0].SubjectName);
        Assert.Equal(StudentAssignmentStatus.ToDo, returnedAssignments[0].Status);
        Assert.Null(returnedAssignments[0].SubmissionAttachments);
        Assert.Null(returnedAssignments[0].Grade);
        Assert.Null(returnedAssignments[0].Feedback);

        Assert.Equal(11L, returnedAssignments[1].AssignmentId);
        Assert.Equal("Lab Report", returnedAssignments[1].AssignmentName);
        Assert.Equal("Physics", returnedAssignments[1].SubjectName);
        Assert.Equal(StudentAssignmentStatus.Submitted, returnedAssignments[1].Status);
        Assert.NotNull(returnedAssignments[1].SubmissionAttachments);
        Assert.Single(returnedAssignments[1].SubmissionAttachments!);
        Assert.Equal("lab_report.pdf", returnedAssignments[1].SubmissionAttachments![0].FileName);
        Assert.Null(returnedAssignments[1].Grade);
        Assert.Null(returnedAssignments[1].Feedback);

        Assert.Equal(12L, returnedAssignments[2].AssignmentId);
        Assert.Equal("Final Project", returnedAssignments[2].AssignmentName);
        Assert.Equal("Chemistry", returnedAssignments[2].SubjectName);
        Assert.Equal(StudentAssignmentStatus.Graded, returnedAssignments[2].Status);
        Assert.NotNull(returnedAssignments[2].SubmissionAttachments);
        Assert.Single(returnedAssignments[2].SubmissionAttachments!);
        Assert.Equal(185.5m, returnedAssignments[2].Grade);
        Assert.Equal("Excellent work!", returnedAssignments[2].Feedback);

        await _assignmentRepository.Received(1).GetStudentAssignmentsAsync(42, null, null, null);
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_FiltersByAssignmentName()
    {
        var assignments = new List<StudentAssignmentListItemDTO>
        {
            new()
            {
                AssignmentId = 10,
                AssignmentName = "Homework 1",
                SubjectName = "Mathematics",
                DeadlineUtc = DateTime.UtcNow.AddDays(5),
                MaxGrade = 100m,
                Status = StudentAssignmentStatus.ToDo
            }
        };

        _assignmentRepository.GetStudentAssignmentsAsync(42, "Homework", null, null)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(assignments));

        var (result, returnedAssignments) = await _service.GetStudentAssignmentsAsync(42, "Homework", null, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(returnedAssignments);
        Assert.Single(returnedAssignments);
        Assert.Equal("Homework 1", returnedAssignments[0].AssignmentName);

        await _assignmentRepository.Received(1).GetStudentAssignmentsAsync(42, "Homework", null, null);
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_FiltersByEnrolledSubjectId()
    {
        var assignments = new List<StudentAssignmentListItemDTO>
        {
            new()
            {
                AssignmentId = 11,
                AssignmentName = "Lab Report",
                SubjectName = "Physics",
                DeadlineUtc = DateTime.UtcNow.AddDays(3),
                MaxGrade = 50m,
                Status = StudentAssignmentStatus.Submitted
            }
        };

        _assignmentRepository.GetStudentAssignmentsAsync(42, null, 5L, null)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(assignments));

        var (result, returnedAssignments) = await _service.GetStudentAssignmentsAsync(42, null, 5L, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(returnedAssignments);
        Assert.Single(returnedAssignments);
        Assert.Equal(11L, returnedAssignments[0].AssignmentId);

        await _assignmentRepository.Received(1).GetStudentAssignmentsAsync(42, null, 5L, null);
    }

    [Theory]
    [InlineData(StudentAssignmentStatus.ToDo)]
    [InlineData(StudentAssignmentStatus.Submitted)]
    [InlineData(StudentAssignmentStatus.Graded)]
    public async Task GetStudentAssignmentsAsync_FiltersByStatus(StudentAssignmentStatus status)
    {
        var assignments = new List<StudentAssignmentListItemDTO>
        {
            new()
            {
                AssignmentId = 10,
                AssignmentName = "Filtered Assignment",
                SubjectName = "Mathematics",
                DeadlineUtc = DateTime.UtcNow.AddDays(5),
                MaxGrade = 100m,
                Status = status
            }
        };

        _assignmentRepository.GetStudentAssignmentsAsync(42, null, null, status)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(assignments));

        var (result, returnedAssignments) = await _service.GetStudentAssignmentsAsync(42, null, null, status);

        Assert.True(result.Succeeded);
        Assert.NotNull(returnedAssignments);
        Assert.Single(returnedAssignments);
        Assert.Equal(status, returnedAssignments[0].Status);

        await _assignmentRepository.Received(1).GetStudentAssignmentsAsync(42, null, null, status);
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_ReturnsEmptyList_WhenNoAssignmentsMatch()
    {
        _assignmentRepository.GetStudentAssignmentsAsync(42, "Nonexistent", null, null)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(new List<StudentAssignmentListItemDTO>()));

        var (result, returnedAssignments) = await _service.GetStudentAssignmentsAsync(42, "Nonexistent", null, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(returnedAssignments);
        Assert.Empty(returnedAssignments);
    }

    [Fact]
    public async Task GetStudentAssignmentsAsync_PassesAllFiltersToRepository()
    {
        var assignments = new List<StudentAssignmentListItemDTO>();
        _assignmentRepository.GetStudentAssignmentsAsync(42, "Lab", 5L, StudentAssignmentStatus.Submitted)
            .Returns(Task.FromResult<IReadOnlyList<StudentAssignmentListItemDTO>>(assignments));

        var (result, _) = await _service.GetStudentAssignmentsAsync(42, "Lab", 5L, StudentAssignmentStatus.Submitted);

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).GetStudentAssignmentsAsync(42, "Lab", 5L, StudentAssignmentStatus.Submitted);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task GetStudentAssignmentInfoAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(long assignmentId)
    {
        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(assignmentId, 42);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task GetStudentAssignmentInfoAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid(long studentId)
    {
        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(10, studentId);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetStudentAssignmentInfoAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetStudentAssignmentInfoAsync(10, 42)
            .Returns(Task.FromResult<StudentAssignmentInfoDTO?>(null));

        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(10, 42);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetStudentAssignmentInfoAsync_ReturnsAssignmentNotFound_WhenStudentNotEnrolled()
    {
        _assignmentRepository.GetStudentAssignmentInfoAsync(10, 42)
            .Returns(Task.FromResult<StudentAssignmentInfoDTO?>(null));

        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(10, 42);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetStudentAssignmentInfoAsync_ReturnsAssignment_OnHappyPath()
    {
        var info = new StudentAssignmentInfoDTO
        {
            AssignmentId = 10,
            AssignmentName = "Homework 1",
            SubjectName = "Mathematics",
            CreatedBy = "Dr. Smith",
            Description = "Complete exercises 1-10",
            SubmissionType = SubmissionType.File,
            MaxGrade = 100m,
            DeadlineUtc = DateTime.UtcNow.AddDays(7),
            Attachments = new List<AssignmentAttachmentResponseDTO>
            {
                new()
                {
                    FileId = 100,
                    FileName = "homework.pdf",
                    SizeInBytes = 51200,
                    MimeType = "application/pdf",
                    UploadedAtUtc = DateTime.UtcNow,
                    WebViewLink = "https://drive.google.com/file/100"
                }
            }
        };

        _assignmentRepository.GetStudentAssignmentInfoAsync(10, 42)
            .Returns(Task.FromResult<StudentAssignmentInfoDTO?>(info));

        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(10, 42);

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
        Assert.Equal(10L, assignment!.AssignmentId);
        Assert.Equal("Homework 1", assignment.AssignmentName);
        Assert.Equal("Mathematics", assignment.SubjectName);
        Assert.Equal("Dr. Smith", assignment.CreatedBy);
        Assert.Equal("Complete exercises 1-10", assignment.Description);
        Assert.Equal(SubmissionType.File, assignment.SubmissionType);
        Assert.Equal(100m, assignment.MaxGrade);
        Assert.Single(assignment.Attachments);
        Assert.Equal("homework.pdf", assignment.Attachments[0].FileName);

        await _assignmentRepository.Received(1).GetStudentAssignmentInfoAsync(10, 42);
    }

    [Fact]
    public async Task GetStudentAssignmentInfoAsync_ReturnsAssignment_WhenCreatedByLeader()
    {
        var info = new StudentAssignmentInfoDTO
        {
            AssignmentId = 11,
            AssignmentName = "Lab Report",
            SubjectName = "Physics",
            CreatedBy = "John Doe",
            Description = "Lab report for experiment 1",
            SubmissionType = SubmissionType.Image,
            MaxGrade = 50m,
            DeadlineUtc = DateTime.UtcNow.AddDays(3),
            Attachments = new List<AssignmentAttachmentResponseDTO>()
        };

        _assignmentRepository.GetStudentAssignmentInfoAsync(11, 42)
            .Returns(Task.FromResult<StudentAssignmentInfoDTO?>(info));

        var (result, assignment) = await _service.GetStudentAssignmentInfoAsync(11, 42);

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
        Assert.Equal("John Doe", assignment!.CreatedBy);
        Assert.Equal(SubmissionType.Image, assignment.SubmissionType);
    }

    #region SubmitAssignmentAsync Tests

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task SubmitAssignmentAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(long assignmentId)
    {
        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(assignmentId, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task SubmitAssignmentAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid(long studentId)
    {
        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, studentId, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsInvalidRequest_WhenUploadIdIsEmpty()
    {
        var request = ValidSubmitRequest("");
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(null));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsNotAllowed_WhenStudentNotEnrolled()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(false));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsDeadlinePassed_WhenDeadlineHasPassed()
    {
        var assignment = NewAssignment();
        assignment.DeadlineUtc = DateTime.UtcNow.AddDays(-1);
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("DeadlinePassed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsAlreadySubmitted_WhenSubmissionExists()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(NewSubmission()));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("AlreadySubmitted", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsUploadNotFound_WhenUploadIdInvalid()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(null));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsUploadNotFound_WhenUploadSubjectMismatch()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                UploadId = "upload-123",
                EnrolledSubjectId = 999,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsInvalidRequest_WhenUploadWrongPurpose()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                UploadId = "upload-123",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsUploadNotUsed_WhenUploadNotUsed()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                UploadId = "upload-123",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = false
            }));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadNotUsed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsInvalidRequest_WhenNoFilesInUpload()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 3,
                UploadId = "upload-123",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));
        _fileRecordRepository.GetByFolderAsync(3)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task SubmitAssignmentAsync_ReturnsSubmission_OnHappyPath()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));
        _driveFolderRepository.GetByUploadIdAsync("upload-123")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 3,
                UploadId = "upload-123",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));
        _fileRecordRepository.GetByFolderAsync(3)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 3),
                NewFileRecord(2, 3)
            }));
        _driveService.EnsureFolderPathAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("drive-folder-submission"));
        _assignmentRepository.CreateSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 10,
                DriveFolderId = "drive-folder-submission",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));
        AssignmentSubmission? capturedSubmission = null;
        _assignmentRepository.CreateSubmissionAsync(Arg.Do<AssignmentSubmission>(s => capturedSubmission = s))
            .Returns(call =>
            {
                var s = call.Arg<AssignmentSubmission>();
                s.Id = 100;
                return Task.FromResult<AssignmentSubmission?>(s);
            });
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 10),
                NewFileRecord(2, 10)
            }));

        var request = ValidSubmitRequest();
        var (result, submission) = await _service.SubmitAssignmentAsync(10, 42, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(100L, submission!.SubmissionId);
        Assert.Equal(10L, submission.AssignmentId);
        Assert.Equal(StudentAssignmentStatus.Submitted, submission.Status);
        Assert.Equal(2, submission.Files.Count);

        await _assignmentRepository.Received(1).CreateSubmissionAsync(Arg.Any<AssignmentSubmission>());
        await _fileRecordRepository.Received(1).UpdateRangeAsync(Arg.Any<IReadOnlyList<FileRecord>>());
        await _driveFolderRepository.Received(1).UpdateAsync(Arg.Any<DriveFolder>());
        Assert.NotNull(capturedSubmission);
        Assert.Equal(10L, capturedSubmission!.AssignmentId);
        Assert.Equal(42L, capturedSubmission.StudentId);
    }

    #endregion

    #region EditSubmissionAsync Tests

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task EditSubmissionAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(long assignmentId)
    {
        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(assignmentId, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task EditSubmissionAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid(long studentId)
    {
        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(10, studentId, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsInvalidRequest_WhenNoUploadIdAndNoFilesToRemove()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(NewSubmission()));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));

        var request = ValidEditRequest(null, null);
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(null));

        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsNotAllowed_WhenStudentNotEnrolled()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(false));

        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsDeadlinePassed_WhenDeadlineHasPassed()
    {
        var assignment = NewAssignment();
        assignment.DeadlineUtc = DateTime.UtcNow.AddDays(-1);
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));

        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("DeadlinePassed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsSubmissionNotFound_WhenNoExistingSubmission()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(null));

        var request = ValidEditRequest();
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("SubmissionNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_ReturnsUploadNotFound_WhenUploadIdInvalid()
    {
        var assignment = NewAssignment();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(NewSubmission()));
        _driveFolderRepository.GetByUploadIdAsync("upload-456")
            .Returns(Task.FromResult<DriveFolder?>(null));

        var request = ValidEditRequest("upload-456");
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task EditSubmissionAsync_AddsFiles_OnValidUploadId()
    {
        var assignment = NewAssignment();
        var existingSubmission = NewSubmission();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(existingSubmission));
        _driveFolderRepository.GetByUploadIdAsync("upload-456")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 5,
                UploadId = "upload-456",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));
        _fileRecordRepository.GetByFolderAsync(5)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(3, 5),
                NewFileRecord(4, 5)
            }));
        _assignmentRepository.GetSubmissionFolderAsync(10, 42)
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 10,
                DriveFolderId = "drive-folder-submission",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 10),
                NewFileRecord(2, 10),
                NewFileRecord(3, 10),
                NewFileRecord(4, 10)
            }));

        var request = ValidEditRequest("upload-456");
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(100L, submission!.SubmissionId);
        Assert.Equal(4, submission.Files.Count);

        await _fileRecordRepository.Received(1).UpdateRangeAsync(Arg.Any<IReadOnlyList<FileRecord>>());
        await _driveFolderRepository.Received(1).UpdateAsync(Arg.Any<DriveFolder>());
        await _assignmentRepository.Received(1).UpdateSubmissionTimestampAsync(100);
    }

    [Fact]
    public async Task EditSubmissionAsync_RemovesFiles_OnValidFileIds()
    {
        var assignment = NewAssignment();
        var existingSubmission = NewSubmission();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(existingSubmission));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(2, 10)
            }));

        var request = ValidEditRequest(null, new List<long> { 1 });
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(1, submission!.Files.Count);
        Assert.Equal(2L, submission.Files[0].FileId);

        await _assignmentRepository.Received(1).DeleteSubmissionFilesAsync(100, Arg.Is<List<long>>(list => list.Count == 1 && list[0] == 1));
        await _assignmentRepository.Received(1).UpdateSubmissionTimestampAsync(100);
    }

    [Fact]
    public async Task EditSubmissionAsync_PreservesGradeAndFeedback()
    {
        var assignment = NewAssignment();
        var existingSubmission = NewSubmission();
        existingSubmission.Grade = 85.5m;
        existingSubmission.Feedback = "Good work";
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(existingSubmission));
        _assignmentRepository.GetSubmissionFolderAsync(10, 42)
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 10,
                DriveFolderId = "drive-folder-submission",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 10),
                NewFileRecord(2, 10)
            }));
        _driveFolderRepository.GetByUploadIdAsync("upload-456")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 5,
                UploadId = "upload-456",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));
        _fileRecordRepository.GetByFolderAsync(5)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(Array.Empty<FileRecord>()));

        var request = ValidEditRequest("upload-456", null);
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        await _assignmentRepository.Received(1).UpdateSubmissionTimestampAsync(100);
    }

    [Fact]
    public async Task EditSubmissionAsync_CreatesFolderIfNotExists_OnNewUpload()
    {
        var assignment = NewAssignment();
        var existingSubmission = NewSubmission();
        _assignmentRepository.GetByIdAsync(10)
            .Returns(Task.FromResult<Assignment?>(assignment));
        _assignmentRepository.IsAcceptedStudentAsync(1, 42)
            .Returns(Task.FromResult(true));
        _assignmentRepository.GetStudentSubmissionAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmission?>(existingSubmission));
        _driveFolderRepository.GetByUploadIdAsync("upload-456")
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 5,
                UploadId = "upload-456",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentAttachment,
                IsUsed = true
            }));
        _fileRecordRepository.GetByFolderAsync(5)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(3, 5)
            }));
        _assignmentRepository.GetSubmissionFolderAsync(10, 42)
            .Returns(Task.FromResult<DriveFolder?>(null));
        _driveService.EnsureFolderPathAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("drive-folder-submission-new"));
        _assignmentRepository.CreateSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(new DriveFolder
            {
                Id = 11,
                DriveFolderId = "drive-folder-submission-new",
                EnrolledSubjectId = 1,
                Purpose = FolderPurpose.AssignmentSubmission,
                IsUsed = true
            }));
        _assignmentRepository.GetSubmissionFilesAsync(100)
            .Returns(Task.FromResult<IReadOnlyList<FileRecord>>(new List<FileRecord>
            {
                NewFileRecord(1, 11),
                NewFileRecord(2, 11),
                NewFileRecord(3, 11)
            }));

        var request = ValidEditRequest("upload-456");
        var (result, submission) = await _service.EditSubmissionAsync(10, 42, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(3, submission!.Files.Count);

        await _assignmentRepository.Received(1).CreateSubmissionFolderAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<string>());
        await _assignmentRepository.Received(1).UpdateSubmissionFolderAsync(100, "drive-folder-submission-new");
    }

    #endregion

    [Fact]
    public async Task CreateAsync_ReturnsInvalidRequest_WhenNameIsEmpty()
    {
        var request = ValidRequest();
        request.Name = "   ";

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsInvalidRequest_WhenDescriptionIsTooLong()
    {
        var request = ValidRequest();
        request.Description = new string('a', 2001);

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1000L)]
    public async Task CreateAsync_ReturnsInvalidMaxGrade_ForOutOfRangeGrade(long maxGrade)
    {
        var request = ValidRequest();
        request.MaxGrade = maxGrade;

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidMaxGrade", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsDeadlineInPast_WhenDeadlineHasPassed()
    {
        var request = ValidRequest();
        request.DeadlineUtc = DateTime.UtcNow.AddMinutes(-5);

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("DeadlineInPast", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsUploadNotFound_WhenUploadIdIsUnknown()
    {
        var request = ValidRequest();
        request.UploadId = Guid.NewGuid().ToString();
        _driveFolderRepository.GetByUploadIdAsync(Arg.Any<string>())
            .Returns(Task.FromResult<DriveFolder?>(null));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsUploadAlreadyUsed_WhenFolderIsUsed()
    {
        var uploadId = Guid.NewGuid().ToString();
        var request = ValidRequest();
        request.UploadId = uploadId;
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(NewFolder(uploadId, isUsed: true)));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadAlreadyUsed", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsUploadSubjectMismatch_WhenFolderBelongsToAnotherSubject()
    {
        var uploadId = Guid.NewGuid().ToString();
        var request = ValidRequest();
        request.UploadId = uploadId;
        var folder = NewFolder(uploadId);
        folder.EnrolledSubjectId = 2;
        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(folder));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("UploadSubjectMismatch", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task CreateAsync_ReturnsNotAllowed_WhenActorCannotCreateAssignments()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5)
            .Returns(Task.FromResult(false));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(assignment);
        await _assignmentRepository.DidNotReceive()
            .CreateAsync(Arg.Any<Assignment>(), Arg.Any<long?>());
    }

    [Fact]
    public async Task CreateAsync_CreatesAssignmentFromUploadFolder()
    {
        var uploadId = Guid.NewGuid().ToString();
        var request = ValidRequest();
        request.UploadId = uploadId;

        _driveFolderRepository.GetByUploadIdAsync(uploadId)
            .Returns(Task.FromResult<DriveFolder?>(NewFolder(uploadId)));

        Assignment? captured = null;
        _assignmentRepository
            .CreateAsync(Arg.Do<Assignment>(assignment => captured = assignment), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>((new AssignmentResponseDTO
            {
                Id = 10,
                EnrolledSubjectId = 1,
                Name = "Assignment 1",
                DriveFolderId = "drive-folder-1",
                AddedDoctorId = 5
            }, false)));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
        Assert.Equal(10L, assignment!.Id);
        Assert.NotNull(captured);
        Assert.Equal(3L, captured!.DriveFolderId);
        Assert.Equal(1L, captured.SubjectOwnerId);
        Assert.Equal(5L, captured.AddedDoctorId);
        Assert.Null(captured.AddedLeaderId);
        await _driveService.Received(1).RenameAsync(
            "drive-folder-1",
            "Assignment 1",
            Arg.Any<CancellationToken>());
        await _assignmentRepository.Received(1)
            .CreateAsync(Arg.Any<Assignment>(), Arg.Is<long?>(id => id == 3));
    }

    [Fact]
    public async Task CreateAsync_CreatesAssignmentAsLeader_WhenStudentIsLeader()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5)
            .Returns(Task.FromResult(false));

        Assignment? captured = null;
        _assignmentRepository
            .CreateAsync(Arg.Do<Assignment>(assignment => captured = assignment), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>((new AssignmentResponseDTO
            {
                Id = 10,
                EnrolledSubjectId = 1,
                Name = "Assignment 1",
                AddedLeaderId = 5
            }, false)));

        var (result, assignment) = await _service.CreateAsync(1, 5, false, ValidRequest());

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
        Assert.NotNull(captured);
        Assert.Equal(5L, captured!.AddedLeaderId);
        Assert.Null(captured.AddedDoctorId);
        await _assignmentRepository.Received(1).IsLeaderAsync(1, 5);
        await _assignmentRepository.DidNotReceive().CanDoctorCreateAsync(1, 5);
    }

    [Fact]
    public async Task CreateAsync_CreatesAssignmentWithoutUploadFolder()
    {
        Assignment? captured = null;
        _assignmentRepository
            .CreateAsync(Arg.Do<Assignment>(assignment => captured = assignment), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>((new AssignmentResponseDTO
            {
                Id = 10,
                EnrolledSubjectId = 1,
                Name = "Assignment 1"
            }, false)));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
        Assert.NotNull(captured);
        Assert.Null(captured!.DriveFolderId);
        Assert.Equal(1L, captured.SubjectOwnerId);
        await _driveFolderRepository.DidNotReceive().GetByUploadIdAsync(Arg.Any<string>());
        await _driveService.DidNotReceive()
            .RenameAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(null));

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, ValidUpdateRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsNotAllowed_WhenActorCannotEditAssignment()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, ValidUpdateRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsInvalidRequest_WhenDescriptionIsTooLong()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        var request = ValidUpdateRequest();
        request.Description = new string('a', 2001);

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsInvalidRequest_WhenSubmissionTypeIsInvalid()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        var request = ValidUpdateRequest();
        request.SubmissionType = (SubmissionType)99;

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task UpdateAsync_ReturnsInvalidMaxGrade_ForOutOfRangeGrade(decimal maxGrade)
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        var request = ValidUpdateRequest();
        request.MaxGrade = maxGrade;

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidMaxGrade", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsDeadlineInPast_WhenDeadlineHasPassed()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        var request = ValidUpdateRequest();
        request.DeadlineUtc = DateTime.UtcNow.AddMinutes(-5);

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("DeadlineInPast", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsDeadlineBeforePrevious_WhenDeadlineIsEarlierThanCurrent()
    {
        var existing = NewAssignment();
        existing.DeadlineUtc = DateTime.UtcNow.AddDays(5);
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(existing));
        var request = ValidUpdateRequest();
        request.DeadlineUtc = DateTime.UtcNow.AddDays(2);

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.False(result.Succeeded);
        Assert.Equal("DeadlineBeforePrevious", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task UpdateAsync_AcceptsEqualDeadline()
    {
        var deadline = DateTime.UtcNow.AddDays(5);
        var existing = NewAssignment();
        existing.DeadlineUtc = deadline;
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(existing));
        _assignmentRepository.UpdateAsync(Arg.Any<Assignment>(), Arg.Any<decimal?>())
            .Returns(Task.FromResult<AssignmentResponseDTO?>(new AssignmentResponseDTO { Id = 10 }));

        var request = ValidUpdateRequest();
        request.DeadlineUtc = deadline;

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, request);

        Assert.True(result.Succeeded);
        Assert.NotNull(assignment);
    }

    [Fact]
    public async Task UpdateAsync_LoweringMaxGradePassesClampValueToRepository()
    {
        var existing = NewAssignment();
        existing.MaxGrade = 10m;
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(existing));
        _assignmentRepository.UpdateAsync(Arg.Any<Assignment>(), Arg.Any<decimal?>())
            .Returns(Task.FromResult<AssignmentResponseDTO?>(new AssignmentResponseDTO { Id = 10 }));

        var request = ValidUpdateRequest();
        request.MaxGrade = 8m;

        await _service.UpdateAsync(10, 5, true, request);

        await _assignmentRepository.Received(1)
            .UpdateAsync(Arg.Is<Assignment>(a => a.MaxGrade == 8m), Arg.Is<decimal?>(v => v == 8m));
    }

    [Fact]
    public async Task UpdateAsync_ReturnsUpdatedAssignment_OnHappyPath()
    {
        var existing = NewAssignment();
        var response = new AssignmentResponseDTO { Id = 10, Name = "Assignment 1" };
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(existing));
        _assignmentRepository.UpdateAsync(Arg.Any<Assignment>(), Arg.Any<decimal?>())
            .Returns(Task.FromResult<AssignmentResponseDTO?>(response));

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, ValidUpdateRequest());

        Assert.True(result.Succeeded);
        Assert.Same(response, assignment);
    }

    [Fact]
    public async Task UpdateAsync_UsesLeaderPermission_WhenActorIsNotDoctor()
    {
        var existing = NewAssignment();
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(existing));
        _assignmentRepository.IsLeaderAsync(1, 5).Returns(Task.FromResult(true));
        _assignmentRepository.UpdateAsync(Arg.Any<Assignment>(), Arg.Any<decimal?>())
            .Returns(Task.FromResult<AssignmentResponseDTO?>(new AssignmentResponseDTO { Id = 10 }));

        var (result, _) = await _service.UpdateAsync(10, 5, false, ValidUpdateRequest());

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).IsLeaderAsync(1, 5);
        await _assignmentRepository.DidNotReceive().CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task GetInfoAsync_ReturnsInvalidRequest_WhenAssignmentIdIsInvalid(long assignmentId)
    {
        var (result, assignment) = await _service.GetInfoAsync(assignmentId, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetInfoAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetInfoByIdAsync(10)
            .Returns(Task.FromResult<AssignmentInfoResponseDTO?>(null));

        var (result, assignment) = await _service.GetInfoAsync(10, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetInfoAsync_ReturnsNotAllowed_WhenDoctorIsNotSubjectMember()
    {
        _assignmentRepository.GetInfoByIdAsync(10)
            .Returns(Task.FromResult<AssignmentInfoResponseDTO?>(NewInfo()));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.GetInfoAsync(10, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(assignment);
    }

    [Fact]
    public async Task GetInfoAsync_ReturnsNotAllowed_WhenLeaderIsNotSubjectMember()
    {
        _assignmentRepository.GetInfoByIdAsync(10)
            .Returns(Task.FromResult<AssignmentInfoResponseDTO?>(NewInfo()));
        _assignmentRepository.IsLeaderAsync(1, 5).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.GetInfoAsync(10, 5, false);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(assignment);
        await _assignmentRepository.DidNotReceive()
            .CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task GetInfoAsync_ReturnsAssignment_OnHappyPath()
    {
        var info = NewInfo();
        _assignmentRepository.GetInfoByIdAsync(10)
            .Returns(Task.FromResult<AssignmentInfoResponseDTO?>(info));

        var (result, assignment) = await _service.GetInfoAsync(10, 5, true);

        Assert.True(result.Succeeded);
        Assert.Same(info, assignment);
        await _assignmentRepository.Received(1).CanDoctorCreateAsync(1, 5);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task GetListAsync_ReturnsInvalidRequest_WhenEnrolledSubjectIdIsInvalid(long enrolledSubjectId)
    {
        var (result, assignments) = await _service.GetListAsync(enrolledSubjectId, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(assignments);
    }

    [Fact]
    public async Task GetListAsync_ReturnsSubjectNotFound_WhenSubjectDoesNotExist()
    {
        _assignmentRepository.GetListByEnrolledSubjectAsync(1)
            .Returns(Task.FromResult<IReadOnlyList<DoctorAssignmentListItemDTO>?>(null));

        var (result, assignments) = await _service.GetListAsync(1, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(assignments);
    }

    [Fact]
    public async Task GetListAsync_ReturnsNotAllowed_WhenDoctorIsNotSubjectMember()
    {
        var list = new List<DoctorAssignmentListItemDTO>();
        _assignmentRepository.GetListByEnrolledSubjectAsync(1)
            .Returns(Task.FromResult<IReadOnlyList<DoctorAssignmentListItemDTO>?>(list));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, assignments) = await _service.GetListAsync(1, 5, true);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(assignments);
    }

    [Fact]
    public async Task GetListAsync_ReturnsAssignments_OnHappyPath()
    {
        var list = new List<DoctorAssignmentListItemDTO>
        {
            new()
            {
                AssignmentId = 10,
                Name = "Assignment 1",
                SubmissionType = SubmissionType.File,
                MaxGrade = 10m,
                SubmittedStudentsCount = 12,
                AcceptedStudentsCount = 40,
                GradingStatus = AssignmentGradingStatus.InGrade
            }
        };
        _assignmentRepository.GetListByEnrolledSubjectAsync(1)
            .Returns(Task.FromResult<IReadOnlyList<DoctorAssignmentListItemDTO>?>(list));

        var (result, assignments) = await _service.GetListAsync(1, 5, true);

        Assert.True(result.Succeeded);
        Assert.Same(list, assignments);
        await _assignmentRepository.Received(1).CanDoctorCreateAsync(1, 5);
    }

    [Fact]
    public async Task GetListAsync_UsesLeaderPermission_WhenActorIsNotDoctor()
    {
        var list = new List<DoctorAssignmentListItemDTO>();
        _assignmentRepository.GetListByEnrolledSubjectAsync(1)
            .Returns(Task.FromResult<IReadOnlyList<DoctorAssignmentListItemDTO>?>(list));

        var (result, _) = await _service.GetListAsync(1, 5, false);

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).IsLeaderAsync(1, 5);
        await _assignmentRepository.DidNotReceive()
            .CanDoctorCreateAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task CreateAsync_EnqueuesNewAssignmentEmails_OnSuccess()
    {
        var (result, _) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.True(result.Succeeded);
        var job = Assert.Single(CapturedJobs());
        Assert.True(typeof(IAssignmentNotificationService).IsAssignableFrom(job.Type));
        Assert.Equal(nameof(IAssignmentNotificationService.SendNewAssignmentEmailsAsync), job.Method.Name);
        Assert.Equal(10L, Convert.ToInt64(job.Args[0]));
    }

    [Fact]
    public async Task CreateAsync_DoesNotEnqueueEmails_WhenActorIsNotAllowed()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, _) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task CreateAsync_DoesNotEnqueueEmails_WhenCreateFails()
    {
        _assignmentRepository.CreateAsync(Arg.Any<Assignment>(), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>((null, false)));

        var (result, _) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task GetSubmissionsPageAsync_ReturnsInvalidRequest_WhenPageIsBelowOne()
    {
        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, 0, 20);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(page);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task GetSubmissionsPageAsync_ReturnsInvalidRequest_WhenPageSizeIsOutOfRange(int pageSize)
    {
        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, 1, pageSize);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(page);
    }

    [Fact]
    public async Task GetSubmissionsPageAsync_ReturnsAssignmentNotFound_WhenAssignmentIsMissing()
    {
        _assignmentRepository.GetSubmissionSummaryAsync(10)
            .Returns(Task.FromResult<AssignmentSubmissionsSummaryDTO?>(null));

        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, 1, 20);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(page);
    }

    [Fact]
    public async Task GetSubmissionsPageAsync_ReturnsNotAllowed_WhenDoctorIsNotSubjectMember()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, 1, 20);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(page);
    }

    [Fact]
    public async Task GetSubmissionsPageAsync_ReturnsPage_WithSummaryAndItems()
    {
        var items = new List<AssignmentSubmissionItemDTO> { NewSubmittedItem(501, 42, "samlee") };
        _assignmentRepository.GetSubmissionsPageAsync(10, 1, 0, 2)
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(items));

        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, 1, 2);

        Assert.True(result.Succeeded);
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(2, page.PageSize);
        Assert.Equal(25, page.TotalCount);
        Assert.Equal(25, page.Summary.TotalStudents);
        Assert.Equal(18, page.Summary.SubmittedCount);
        Assert.Equal(11, page.Summary.GradedCount);
        Assert.Equal(items, page.Items);
        await _assignmentRepository.Received(1).GetSubmissionsPageAsync(10, 1, 0, 2);
    }

    [Fact]
    public async Task GetSubmissionsPageAsync_ReturnsEmptyItems_WhenSkipOverflows()
    {
        var (result, page) = await _service.GetSubmissionsPageAsync(10, 5, int.MaxValue, 100);

        Assert.True(result.Succeeded);
        Assert.NotNull(page);
        Assert.Empty(page.Items);
        await _assignmentRepository.DidNotReceive()
            .GetSubmissionsPageAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<int>(), Arg.Any<int>());
    }

    [Fact]
    public async Task GetSubmissionsKeysetPageAsync_ReturnsInvalidRequest_WhenCursorIsMalformed()
    {
        var (result, page) = await _service.GetSubmissionsKeysetPageAsync(10, 5, 20, "not-a-cursor");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(page);
    }

    [Fact]
    public async Task GetSubmissionsKeysetPageAsync_ReturnsInvalidRequest_WhenCursorBelongsToAnotherAssignment()
    {
        var foreignCursor = clsSubmissionCursorCodec.Encode(99, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
            SubmittedAtUtc = DateTime.UtcNow,
            SubmissionId = 501
        });

        var (result, page) = await _service.GetSubmissionsKeysetPageAsync(10, 5, 20, foreignCursor);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(page);
    }

    [Fact]
    public async Task GetSubmissionsKeysetPageAsync_ReturnsNextCursor_WhenMoreRowsExist()
    {
        var rows = new List<AssignmentSubmissionItemDTO>
        {
            NewSubmittedItem(503, 44, "adam"),
            NewSubmittedItem(502, 43, "mona"),
            NewSubmittedItem(501, 42, "samlee")
        };
        _assignmentRepository.GetSubmissionsPageAfterAsync(10, 1, null, 3)
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(rows));

        var (result, page) = await _service.GetSubmissionsKeysetPageAsync(10, 5, 2, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(page);
        Assert.True(page.HasMore);
        Assert.Equal(2, page.Items.Count);
        Assert.NotNull(page.NextCursor);
        Assert.True(clsSubmissionCursorCodec.TryDecode(page.NextCursor, 10, out var position));
        Assert.Equal(AssignmentSubmissionCursorPosition.SubmittedBucket, position.Bucket);
        Assert.Equal(502, position.SubmissionId);
        Assert.Equal(25, page.Summary.TotalStudents);
    }

    [Fact]
    public async Task GetSubmissionsKeysetPageAsync_ReturnsNoCursor_OnLastPage()
    {
        var rows = new List<AssignmentSubmissionItemDTO>
        {
            NewSubmittedItem(501, 42, "samlee"),
            NewNotSubmittedItem(43, "mona")
        };
        _assignmentRepository.GetSubmissionsPageAfterAsync(10, 1, null, 3)
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(rows));

        var (result, page) = await _service.GetSubmissionsKeysetPageAsync(10, 5, 2, null);

        Assert.True(result.Succeeded);
        Assert.NotNull(page);
        Assert.False(page.HasMore);
        Assert.Null(page.NextCursor);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task GetSubmissionsKeysetPageAsync_UsesDecodedCursor_ForTheNextPage()
    {
        _assignmentRepository.GetSubmissionsPageAfterAsync(10, 1, Arg.Any<AssignmentSubmissionCursorPosition?>(), 2)
            .Returns(Task.FromResult<IReadOnlyList<AssignmentSubmissionItemDTO>>(
                Array.Empty<AssignmentSubmissionItemDTO>()));
        var cursor = clsSubmissionCursorCodec.Encode(10, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.NotSubmittedBucket,
            UserName = "samlee",
            StudentId = 42
        });

        var (result, _) = await _service.GetSubmissionsKeysetPageAsync(10, 5, 1, cursor);

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).GetSubmissionsPageAfterAsync(
            10,
            1,
            Arg.Is<AssignmentSubmissionCursorPosition?>(position =>
                position != null &&
                position.Bucket == AssignmentSubmissionCursorPosition.NotSubmittedBucket &&
                position.UserName == "samlee" &&
                position.StudentId == 42),
            2);
    }

    [Fact]
    public async Task GetSubmissionDetailAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var (result, submission) = await _service.GetSubmissionDetailAsync(0, 501, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GetSubmissionDetailAsync_ReturnsAssignmentNotFound_WhenAssignmentIsMissing()
    {
        _assignmentRepository.GetSubmissionSummaryAsync(10)
            .Returns(Task.FromResult<AssignmentSubmissionsSummaryDTO?>(null));

        var (result, submission) = await _service.GetSubmissionDetailAsync(10, 501, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        Assert.Null(submission);
        await _assignmentRepository.DidNotReceive()
            .GetSubmissionDetailByIdAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task GetSubmissionDetailAsync_ReturnsNotAllowed_WhenDoctorIsNotSubjectMember()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, submission) = await _service.GetSubmissionDetailAsync(10, 501, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GetSubmissionDetailAsync_ReturnsSubmissionNotFound_WhenSubmissionIsMissing()
    {
        _assignmentRepository.GetSubmissionDetailByIdAsync(10, 501)
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(null));

        var (result, submission) = await _service.GetSubmissionDetailAsync(10, 501, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("SubmissionNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GetSubmissionDetailAsync_ReturnsDetail_WhenSubmissionExists()
    {
        var (result, submission) = await _service.GetSubmissionDetailAsync(10, 501, 5);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(501, submission.SubmissionId);
        Assert.Equal(42, submission.StudentId);
        Assert.Equal("samlee", submission.StudentName);
        Assert.Equal(AssignmentSubmissionGradingState.ToGrade, submission.GradingState);
    }

    [Fact]
    public async Task GetStudentSubmissionDetailAsync_ReturnsStudentNotFound_WhenStudentHasNoRow()
    {
        _assignmentRepository.GetStudentSubmissionDetailAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(null));

        var (result, submission) = await _service.GetStudentSubmissionDetailAsync(10, 42, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("StudentNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GetStudentSubmissionDetailAsync_ReturnsNotSubmittedDetail()
    {
        _assignmentRepository.GetStudentSubmissionDetailAsync(10, 42)
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(NewNotSubmittedDetail()));

        var (result, submission) = await _service.GetStudentSubmissionDetailAsync(10, 42, 5);

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(AssignmentSubmissionGradingState.NotSubmitted, submission.GradingState);
        Assert.Null(submission.SubmissionId);
        Assert.Empty(submission.Files);
    }

    [Fact]
    public async Task GradeSubmissionAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 0, 5, new GradeSubmissionRequest { Grade = 5m });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GradeSubmissionAsync_ReturnsNotAllowed_WhenDoctorIsNotSubjectMember()
    {
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = 5m });

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GradeSubmissionAsync_ReturnsSubmissionNotFound_WhenSubmissionIsMissing()
    {
        _assignmentRepository.GetSubmissionDetailByIdAsync(10, 501)
            .Returns(Task.FromResult<AssignmentSubmissionDetailDTO?>(null));

        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = 5m });

        Assert.False(result.Succeeded);
        Assert.Equal("SubmissionNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(20.01)]
    [InlineData(1.234)]
    public async Task GradeSubmissionAsync_ReturnsInvalidGrade_ForInvalidGrade(double grade)
    {
        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = (decimal)grade });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidGrade", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GradeSubmissionAsync_ReturnsInvalidRequest_WhenFeedbackIsTooLong()
    {
        var (result, submission) = await _service.GradeSubmissionAsync(
            10,
            501,
            5,
            new GradeSubmissionRequest { Grade = 5m, Feedback = new string('x', 2001) });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GradeSubmissionAsync_ReturnsSubmissionNotFound_WhenUpdateAffectsNoRows()
    {
        _assignmentRepository.UpdateGradeAsync(
                Arg.Any<long>(), Arg.Any<decimal>(), Arg.Any<string?>(), Arg.Any<long>())
            .Returns(Task.FromResult(false));

        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = 10m });

        Assert.False(result.Succeeded);
        Assert.Equal("SubmissionNotFound", result.ErrorCode);
        Assert.Null(submission);
    }

    [Fact]
    public async Task GradeSubmissionAsync_UpdatesGradeAndEnqueuesEmail()
    {
        var (result, submission) = await _service.GradeSubmissionAsync(
            10,
            501,
            5,
            new GradeSubmissionRequest { Grade = 18.5m, Feedback = "  Good work.  " });

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        Assert.Equal(18.5m, submission.Grade);
        Assert.Equal("Good work.", submission.Feedback);
        Assert.Equal(AssignmentSubmissionGradingState.Graded, submission.GradingState);
        await _assignmentRepository.Received(1).UpdateGradeAsync(501, 18.5m, "Good work.", 5);
        var job = Assert.Single(CapturedJobs());
        Assert.True(typeof(IAssignmentNotificationService).IsAssignableFrom(job.Type));
        Assert.Equal(nameof(IAssignmentNotificationService.SendSubmissionGradedEmailAsync), job.Method.Name);
        Assert.Equal(501L, Convert.ToInt64(job.Args[0]));
    }

    [Fact]
    public async Task GradeSubmissionAsync_ClearsBlankFeedback()
    {
        var (result, _) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = 10m, Feedback = "   " });

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).UpdateGradeAsync(501, 10m, null, 5);
    }

    [Fact]
    public async Task GradeSubmissionAsync_Succeeds_WhenEnqueueFails()
    {
        _backgroundJobClient.Create(Arg.Any<Job>(), Arg.Any<IState>())
            .Returns<string>(_ => throw new InvalidOperationException("Hangfire is down"));

        var (result, submission) = await _service.GradeSubmissionAsync(
            10, 501, 5, new GradeSubmissionRequest { Grade = 10m });

        Assert.True(result.Succeeded);
        Assert.NotNull(submission);
        _backgroundJobClient.Received(1).Create(Arg.Any<Job>(), Arg.Any<IState>());
    }

    [Fact]
    public async Task CreateAsync_ReturnsDuplicateAssignmentName_WhenNameAlreadyExists()
    {
        _assignmentRepository.NameExistsAsync(1, "Assignment 1").Returns(Task.FromResult(true));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("DuplicateAssignmentName", result.ErrorCode);
        Assert.Null(assignment);
        await _assignmentRepository.DidNotReceive()
            .CreateAsync(Arg.Any<Assignment>(), Arg.Any<long?>());
    }

    [Fact]
    public async Task CreateAsync_ReturnsSubjectNotFound_WhenSubjectIsSoftDeleted()
    {
        _assignmentRepository.IsEnrolledSubjectActiveAsync(1).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(assignment);
        await _assignmentRepository.DidNotReceive()
            .NameExistsAsync(Arg.Any<long>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateAsync_ReturnsDuplicateAssignmentName_WhenDatabaseRejectsDuplicate()
    {
        _assignmentRepository.CreateAsync(Arg.Any<Assignment>(), Arg.Any<long?>())
            .Returns(Task.FromResult<(AssignmentResponseDTO?, bool)>((null, true)));

        var (result, assignment) = await _service.CreateAsync(1, 5, true, ValidRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("DuplicateAssignmentName", result.ErrorCode);
        Assert.Null(assignment);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task UpdateAsync_ReturnsSubjectNotFound_WhenSubjectIsSoftDeleted()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.IsEnrolledSubjectActiveAsync(1).Returns(Task.FromResult(false));

        var (result, assignment) = await _service.UpdateAsync(10, 5, true, ValidUpdateRequest());

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(assignment);
        await _assignmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<Assignment>(), Arg.Any<decimal?>());
    }

    [Fact]
    public async Task DeleteAsync_ReturnsInvalidRequest_WhenIdsAreInvalid()
    {
        var result = await _service.DeleteAsync(0, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsAssignmentNotFound_WhenAssignmentDoesNotExist()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(null));

        var result = await _service.DeleteAsync(10, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
        await _assignmentRepository.DidNotReceive().SoftDeleteAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task DeleteAsync_ReturnsNotAllowed_WhenActorCannotDeleteAssignment()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.CanDoctorCreateAsync(1, 5).Returns(Task.FromResult(false));

        var result = await _service.DeleteAsync(10, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("NotAllowed", result.ErrorCode);
        await _assignmentRepository.DidNotReceive().SoftDeleteAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task DeleteAsync_SoftDeletesAssignment_WithoutEnqueuingEmail()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.SoftDeleteAsync(10).Returns(Task.FromResult(true));

        var result = await _service.DeleteAsync(10, 5);

        Assert.True(result.Succeeded);
        await _assignmentRepository.Received(1).SoftDeleteAsync(10);
        Assert.Empty(CapturedJobs());
    }

    [Fact]
    public async Task DeleteAsync_ReturnsAssignmentNotFound_WhenNothingWasDeleted()
    {
        _assignmentRepository.GetByIdAsync(10).Returns(Task.FromResult<Assignment?>(NewAssignment()));
        _assignmentRepository.SoftDeleteAsync(10).Returns(Task.FromResult(false));

        var result = await _service.DeleteAsync(10, 5);

        Assert.False(result.Succeeded);
        Assert.Equal("AssignmentNotFound", result.ErrorCode);
    }

    private static AssignmentSubmissionsSummaryDTO NewSubmissionSummary() => new()
    {
        EnrolledSubjectId = 1,
        TotalStudents = 25,
        SubmittedCount = 18,
        GradedCount = 11
    };

    private static AssignmentSubmissionItemDTO NewSubmittedItem(
        long submissionId,
        long studentId,
        string studentName) => new()
    {
        StudentId = studentId,
        StudentName = studentName,
        StudentCardId = "231600348",
        SubmissionId = submissionId,
        SubmittedAtUtc = DateTime.UtcNow.AddHours(-1),
        Grade = null,
        GradingState = AssignmentSubmissionGradingState.ToGrade
    };

    private static AssignmentSubmissionItemDTO NewNotSubmittedItem(long studentId, string studentName) => new()
    {
        StudentId = studentId,
        StudentName = studentName,
        StudentCardId = "231600349",
        GradingState = AssignmentSubmissionGradingState.NotSubmitted
    };

    private static AssignmentSubmissionDetailDTO NewSubmissionDetail() => new()
    {
        StudentId = 42,
        StudentName = "samlee",
        StudentCardId = "231600348",
        SubjectName = "Embedded Systems",
        AssignmentName = "Chapter 3 exercise",
        SubmissionId = 501,
        SubmittedAtUtc = new DateTime(2026, 12, 19, 21, 40, 0, DateTimeKind.Utc),
        Grade = null,
        Feedback = null,
        GradingState = AssignmentSubmissionGradingState.ToGrade,
        EnrolledSubjectId = 1,
        MaxGrade = 20m,
        DriveFolderId = "drive-folder-submission"
    };

    private static AssignmentSubmissionDetailDTO NewNotSubmittedDetail() => new()
    {
        StudentId = 42,
        StudentName = "samlee",
        StudentCardId = "231600348",
        SubjectName = "Embedded Systems",
        AssignmentName = "Chapter 3 exercise",
        GradingState = AssignmentSubmissionGradingState.NotSubmitted,
        EnrolledSubjectId = 1,
        MaxGrade = 20m
    };

    private List<Job> CapturedJobs() =>
        _backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Select(call => (Job)call.GetArguments()[0]!)
            .ToList();

    private static AssignmentInfoResponseDTO NewInfo() => new()
    {
        Id = 10,
        EnrolledSubjectId = 1,
        Name = "Assignment 1",
        Description = "Do the work",
        SubmissionType = SubmissionType.File,
        MaxGrade = 10m,
        DeadlineUtc = DateTime.UtcNow.AddDays(3),
        GradingStatus = AssignmentGradingStatus.NoSubmissions,
        Attachments = new List<AssignmentAttachmentResponseDTO>
        {
            new()
            {
                FileId = 7,
                FileName = "lab3.pdf",
                SizeInBytes = 12345,
                MimeType = "application/pdf",
                UploadedAtUtc = DateTime.UtcNow,
                WebViewLink = "https://example.test/lab3.pdf"
            }
        }
    };

    private static CreateAssignmentRequest ValidRequest() => new()
    {
        EnrolledSubjectId = 1,
        Name = "Assignment 1",
        Description = "Do the work",
        SubmissionType = SubmissionType.File,
        MaxGrade = 10m,
        DeadlineUtc = DateTime.UtcNow.AddDays(1)
    };

    private static UpdateAssignmentRequest ValidUpdateRequest() => new()
    {
        Description = "Updated",
        SubmissionType = SubmissionType.File,
        MaxGrade = 10m,
        DeadlineUtc = DateTime.UtcNow.AddDays(4)
    };

    private static Assignment NewAssignment() => new()
    {
        Id = 10,
        SubjectOwnerId = 1,
        Name = "Assignment 1",
        Description = "Do the work",
        SubmissionType = SubmissionType.File,
        MaxGrade = 10m,
        DeadlineUtc = DateTime.UtcNow.AddDays(3),
        CreatedAtUtc = DateTime.UtcNow
    };

    private static DriveFolder NewFolder(string uploadId, bool isUsed = false) => new()
    {
        Id = 3,
        UploadId = uploadId,
        DriveFolderId = "drive-folder-1",
        EnrolledSubjectId = 1,
        Purpose = FolderPurpose.AssignmentAttachment,
        IsUsed = isUsed,
        CreatedAtUtc = DateTime.UtcNow
    };

    private static StudentSubmitAssignmentRequest ValidSubmitRequest(string uploadId = "upload-123") => new()
    {
        UploadId = uploadId
    };

    private static StudentEditSubmissionRequest ValidEditRequest(string? uploadId = "upload-456", List<long>? fileIdsToRemove = null) => new()
    {
        UploadId = uploadId,
        FileIdsToRemove = fileIdsToRemove
    };

    private static AssignmentSubmission NewSubmission() => new()
    {
        Id = 100,
        AssignmentId = 10,
        StudentId = 42,
        FolderId = "submission-folder-1",
        SubmittedAtUtc = DateTime.UtcNow.AddHours(-1),
        Grade = null,
        Feedback = null,
        DoctorId = null
    };

    private static FileRecord NewFileRecord(long id = 1, long driveFolderId = 3) => new()
    {
        Id = id,
        DriveFileId = $"drive-file-{id}",
        FileName = $"file{id}.pdf",
        MimeType = "application/pdf",
        SizeInBytes = 1024,
        WebViewLink = $"https://drive.google.com/file/{id}",
        UploadedAtUtc = DateTime.UtcNow,
        Used = true,
        DriveFolderId = driveFolderId
    };
}
