using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;

namespace Business_Layer.Services;

public class clsAssignmentService : IAssignmentService
{
    private const int MaxPageSize = 100;

    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveFolderRepository _driveFolderRepository;
    private readonly IFileRecordRepository _fileRecordRepository;
    private readonly IDriveService _driveService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAssignmentNotificationService _notificationService;

    public clsAssignmentService(
        IAssignmentRepository assignmentRepository,
        IDriveFolderRepository driveFolderRepository,
        IFileRecordRepository fileRecordRepository,
        IDriveService driveService,
        IBackgroundJobClient backgroundJobClient,
        IAssignmentNotificationService notificationService)
    {
        _assignmentRepository = assignmentRepository;
        _driveFolderRepository = driveFolderRepository;
        _fileRecordRepository = fileRecordRepository;
        _driveService = driveService;
        _backgroundJobClient = backgroundJobClient;
        _notificationService = notificationService;
    }

    public async Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> CreateAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        CreateAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (enrolledSubjectId <= 0 || actorProfileId <= 0 || request is null)
        {
            return Failure("InvalidRequest", "A valid subject and user profile are required.");
        }

        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200)
        {
            return Failure("InvalidRequest", "The assignment name is required and must be at most 200 characters.");
        }

        var description = string.IsNullOrWhiteSpace(request.Description)
            ? null
            : request.Description.Trim();

        if (description is not null && description.Length > 2000)
        {
            return Failure("InvalidRequest", "The description must be at most 2000 characters.");
        }

        if (request.SubmissionType != SubmissionType.File &&
            request.SubmissionType != SubmissionType.Image)
        {
            return Failure("InvalidRequest", "The submission type must be File or Image.");
        }

        if (request.MaxGrade <= 0 || request.MaxGrade > 999.99m)
        {
            return Failure("InvalidMaxGrade", "The maximum grade must be greater than 0 and at most 999.99.");
        }

        if (request.DeadlineUtc.Kind == DateTimeKind.Local)
        {
            return Failure("InvalidRequest", "The deadline must be expressed in UTC.");
        }

        var deadlineUtc = request.DeadlineUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(request.DeadlineUtc, DateTimeKind.Utc)
            : request.DeadlineUtc;

        if (deadlineUtc <= DateTime.UtcNow)
        {
            return Failure("DeadlineInPast", "The deadline must be in the future.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(enrolledSubjectId, actorProfileId);

        if (!allowed)
        {
            return Failure("NotAllowed", "You are not allowed to create assignments for this subject.");
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(enrolledSubjectId))
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        if (await _assignmentRepository.NameExistsAsync(enrolledSubjectId, name))
        {
            return Failure(
                "DuplicateAssignmentName",
                "An assignment with this name already exists in this subject.");
        }

        DriveFolder? folder = null;
        if (!string.IsNullOrWhiteSpace(request.UploadId))
        {
            var uploadId = request.UploadId.Trim();
            if (!Guid.TryParse(uploadId, out _))
            {
                return Failure("InvalidRequest", "A valid upload ID is required.");
            }

            folder = await _driveFolderRepository.GetByUploadIdAsync(uploadId);
            if (folder is null)
            {
                return Failure("UploadNotFound", "The upload could not be found.");
            }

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

            if (!await _driveService.RenameAsync(folder.DriveFolderId, name, cancellationToken))
            {
                return Failure("UploadNotFound", "The upload folder could not be found.");
            }
        }

        var assignment = new Assignment
        {
            SubjectOwnerId = folder?.EnrolledSubjectId ?? enrolledSubjectId,
            Name = name,
            Description = description,
            SubmissionType = request.SubmissionType,
            MaxGrade = request.MaxGrade,
            DeadlineUtc = deadlineUtc,
            DriveFolderId = folder?.Id,
            AddedDoctorId = isDoctor ? actorProfileId : null,
            AddedLeaderId = isDoctor ? null : actorProfileId,
            CreatedAtUtc = DateTime.UtcNow
        };

        var created = await _assignmentRepository.CreateAsync(assignment, folder?.Id);
        if (created.DuplicateName)
        {
            return Failure(
                "DuplicateAssignmentName",
                "An assignment with this name already exists in this subject.");
        }

        if (created.Assignment is null)
        {
            return Failure("UploadAlreadyUsed", "This upload has already been used.");
        }

        EnqueueNewAssignmentEmails(created.Assignment.Id);
        return (OperationResult.Success(), created.Assignment);
    }

    public async Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> UpdateAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        UpdateAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0 || request is null)
        {
            return Failure("InvalidRequest", "A valid assignment and user profile are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return Failure("AssignmentNotFound", "The assignment could not be found.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(assignment.SubjectOwnerId, actorProfileId);

        if (!allowed)
        {
            return Failure("NotAllowed", "You are not allowed to edit this assignment.");
        }

        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(assignment.SubjectOwnerId))
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var description = string.IsNullOrWhiteSpace(request.Description)
            ? null
            : request.Description.Trim();

        if (description is not null && description.Length > 2000)
        {
            return Failure("InvalidRequest", "The description must be at most 2000 characters.");
        }

        if (request.SubmissionType != SubmissionType.File &&
            request.SubmissionType != SubmissionType.Image)
        {
            return Failure("InvalidRequest", "The submission type must be File or Image.");
        }

        if (request.MaxGrade <= 0 || request.MaxGrade > 999.99m)
        {
            return Failure("InvalidMaxGrade", "The maximum grade must be greater than 0 and at most 999.99.");
        }

        if (request.DeadlineUtc.Kind == DateTimeKind.Local)
        {
            return Failure("InvalidRequest", "The deadline must be expressed in UTC.");
        }

        var deadlineUtc = request.DeadlineUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(request.DeadlineUtc, DateTimeKind.Utc)
            : request.DeadlineUtc;

        if (deadlineUtc <= DateTime.UtcNow)
        {
            return Failure("DeadlineInPast", "The deadline must be in the future.");
        }

        if (deadlineUtc < assignment.DeadlineUtc)
        {
            return Failure("DeadlineBeforePrevious", "The deadline cannot be earlier than the current deadline.");
        }

        var clampTo = request.MaxGrade < assignment.MaxGrade ? request.MaxGrade : (decimal?)null;

        assignment.Description = description;
        assignment.SubmissionType = request.SubmissionType;
        assignment.MaxGrade = request.MaxGrade;
        assignment.DeadlineUtc = deadlineUtc;

        var updated = await _assignmentRepository.UpdateAsync(assignment, clampTo);
        return updated is null
            ? Failure("AssignmentNotFound", "The assignment could not be found.")
            : (OperationResult.Success(), updated);
    }

    public async Task<OperationResult> DeleteAsync(
        long assignmentId,
        long actorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return OperationResult.Failed(
                "InvalidRequest", "A valid assignment and user profile are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return OperationResult.Failed("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId))
        {
            return OperationResult.Failed("NotAllowed", "You are not allowed to delete this assignment.");
        }

        return await _assignmentRepository.SoftDeleteAsync(assignmentId)
            ? OperationResult.Success()
            : OperationResult.Failed("AssignmentNotFound", "The assignment could not be found.");
    }

    public async Task<(OperationResult Result, AssignmentPdfDataDTO? Data)> GetAssignmentPdfDataAsync(
        long assignmentId,
        long actorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return FailureAssignmentPdf(
                "InvalidRequest", "A valid assignment and user profile are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailureAssignmentPdf("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, actorProfileId))
        {
            return FailureAssignmentPdf(
                "NotAllowed", "You are not allowed to generate a PDF for this assignment.");
        }

        var data = await _assignmentRepository.GetAssignmentPdfDataAsync(assignmentId);
        return data is null
            ? FailureAssignmentPdf("AssignmentNotFound", "The assignment could not be found.")
            : (OperationResult.Success(), data);
    }

    public async Task<(OperationResult Result, SubjectPdfDataDTO? Data)> GetSubjectPdfDataAsync(
        long enrolledSubjectId,
        long actorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (enrolledSubjectId <= 0 || actorProfileId <= 0)
        {
            return FailureSubjectPdf(
                "InvalidRequest", "A valid subject and user profile are required.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId))
        {
            return FailureSubjectPdf(
                "NotAllowed", "You are not allowed to generate a PDF for this subject.");
        }

        var data = await _assignmentRepository.GetSubjectPdfDataAsync(enrolledSubjectId);
        return data is null
            ? FailureSubjectPdf("SubjectNotFound", "The subject could not be found.")
            : (OperationResult.Success(), data);
    }

    public async Task<(OperationResult Result, IReadOnlyList<StudentAssignmentListItemDTO>? Assignments)> GetStudentAssignmentsAsync(
        long studentId,
        string? assignmentName,
        long? enrolledSubjectId,
        StudentAssignmentStatus? status,
        CancellationToken cancellationToken = default)
    {
        if (studentId <= 0)
        {
            return FailureStudentAssignments("InvalidRequest", "A valid student ID is required.");
        }

        var assignments = await _assignmentRepository.GetStudentAssignmentsAsync(
            studentId, assignmentName, enrolledSubjectId, status);

        return (OperationResult.Success(), assignments);
    }

    private static (OperationResult Result, IReadOnlyList<StudentAssignmentListItemDTO>? Assignments) FailureStudentAssignments(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    public async Task<(OperationResult Result, StudentAssignmentInfoDTO? Assignment)> GetStudentAssignmentInfoAsync(
        long assignmentId,
        long studentId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || studentId <= 0)
        {
            return FailureStudentAssignmentInfo("InvalidRequest", "A valid assignment and student ID are required.");
        }

        var assignment = await _assignmentRepository.GetStudentAssignmentInfoAsync(assignmentId, studentId);

        if (assignment is null)
        {
            return FailureStudentAssignmentInfo("AssignmentNotFound", "The assignment could not be found or you are not enrolled in this subject.");
        }

        return (OperationResult.Success(), assignment);
    }

    private static (OperationResult Result, StudentAssignmentInfoDTO? Assignment) FailureStudentAssignmentInfo(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private void EnqueueNewAssignmentEmails(long assignmentId)
    {
        try
        {
            _backgroundJobClient.Enqueue(() =>
                _notificationService.SendNewAssignmentEmailsAsync(assignmentId, CancellationToken.None));
        }
        catch
        {
            // The assignment is already committed; a queueing failure must not change the create result.
        }
    }

    private void EnqueueSubmissionGradedEmail(long submissionId)
    {
        try
        {
            _backgroundJobClient.Enqueue(() =>
                _notificationService.SendSubmissionGradedEmailAsync(submissionId, CancellationToken.None));
        }
        catch
        {
            // The grade is already committed; a queueing failure must not change the grading result.
        }
    }

    public async Task<(OperationResult Result, AssignmentInfoResponseDTO? Assignment)> GetInfoAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return FailureInfo("InvalidRequest", "A valid assignment and user profile are required.");
        }

        var assignment = await _assignmentRepository.GetInfoByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailureInfo("AssignmentNotFound", "The assignment could not be found.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(assignment.EnrolledSubjectId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(assignment.EnrolledSubjectId, actorProfileId);

        return allowed
            ? (OperationResult.Success(), assignment)
            : FailureInfo("NotAllowed", "You are not allowed to view this assignment.");
    }

    public async Task<(OperationResult Result, IReadOnlyList<DoctorAssignmentListItemDTO>? Assignments)> GetListAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default)
    {
        if (enrolledSubjectId <= 0 || actorProfileId <= 0)
        {
            return FailureList("InvalidRequest", "A valid subject and user profile are required.");
        }

        var assignments = await _assignmentRepository.GetListByEnrolledSubjectAsync(enrolledSubjectId);
        if (assignments is null)
        {
            return FailureList("SubjectNotFound", "The subject could not be found.");
        }

        var allowed = isDoctor
            ? await _assignmentRepository.CanDoctorCreateAsync(enrolledSubjectId, actorProfileId)
            : await _assignmentRepository.IsLeaderAsync(enrolledSubjectId, actorProfileId);

        return allowed
            ? (OperationResult.Success(), assignments)
            : FailureList("NotAllowed", "You are not allowed to list assignments for this subject.");
    }

    public async Task<(OperationResult Result, AssignmentSubmissionsPageDTO? Page)> GetSubmissionsPageAsync(
        long assignmentId,
        long actorProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return FailureSubmissionsPage(
                "InvalidRequest", "A valid assignment and user profile are required.");
        }

        if (page < 1)
        {
            return FailureSubmissionsPage("InvalidRequest", "The page number must be at least 1.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            return FailureSubmissionsPage(
                "InvalidRequest", "The page size must be between 1 and 100.");
        }

        var (summaryResult, summary) = await LoadSubmissionSummaryAsync(assignmentId, actorProfileId);
        if (summary is null)
        {
            return FailureSubmissionsPage(
                summaryResult.ErrorCode ?? "InvalidRequest",
                summaryResult.Description ?? string.Empty);
        }

        var skip = (long)(page - 1) * pageSize;
        var items = skip > int.MaxValue
            ? Array.Empty<AssignmentSubmissionItemDTO>()
            : await _assignmentRepository.GetSubmissionsPageAsync(
                assignmentId,
                summary.EnrolledSubjectId,
                (int)skip,
                pageSize);

        return (OperationResult.Success(), new AssignmentSubmissionsPageDTO
        {
            Summary = summary,
            Page = page,
            PageSize = pageSize,
            TotalCount = summary.TotalStudents,
            Items = items.ToList()
        });
    }

    public async Task<(OperationResult Result, AssignmentSubmissionsKeysetPageDTO? Page)> GetSubmissionsKeysetPageAsync(
        long assignmentId,
        long actorProfileId,
        int pageSize,
        string? cursor,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || actorProfileId <= 0)
        {
            return FailureSubmissionsKeysetPage(
                "InvalidRequest", "A valid assignment and user profile are required.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            return FailureSubmissionsKeysetPage(
                "InvalidRequest", "The page size must be between 1 and 100.");
        }

        AssignmentSubmissionCursorPosition? position = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            if (!clsSubmissionCursorCodec.TryDecode(cursor, assignmentId, out var decoded))
            {
                return FailureSubmissionsKeysetPage("InvalidRequest", "A valid cursor is required.");
            }

            position = decoded;
        }

        var (summaryResult, summary) = await LoadSubmissionSummaryAsync(assignmentId, actorProfileId);
        if (summary is null)
        {
            return FailureSubmissionsKeysetPage(
                summaryResult.ErrorCode ?? "InvalidRequest",
                summaryResult.Description ?? string.Empty);
        }

        var rows = await _assignmentRepository.GetSubmissionsPageAfterAsync(
            assignmentId,
            summary.EnrolledSubjectId,
            position,
            pageSize + 1);

        var hasMore = rows.Count > pageSize;
        var items = hasMore ? rows.Take(pageSize).ToList() : rows.ToList();
        var nextCursor = hasMore && items.Count > 0
            ? clsSubmissionCursorCodec.Encode(assignmentId, ToCursorPosition(items[^1]))
            : null;

        return (OperationResult.Success(), new AssignmentSubmissionsKeysetPageDTO
        {
            Summary = summary,
            PageSize = pageSize,
            HasMore = hasMore,
            NextCursor = nextCursor,
            Items = items
        });
    }

    public async Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GetSubmissionDetailAsync(
        long assignmentId,
        long submissionId,
        long actorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || submissionId <= 0 || actorProfileId <= 0)
        {
            return FailureSubmission(
                "InvalidRequest",
                "A valid assignment, submission and user profile are required.");
        }

        var (accessResult, summary) = await LoadSubmissionSummaryAsync(assignmentId, actorProfileId);
        if (summary is null)
        {
            return FailureSubmission(
                accessResult.ErrorCode ?? "InvalidRequest",
                accessResult.Description ?? string.Empty);
        }

        var detail = await _assignmentRepository.GetSubmissionDetailByIdAsync(assignmentId, submissionId);

        return detail is null
            ? FailureSubmission("SubmissionNotFound", "The submission could not be found.")
            : (OperationResult.Success(), detail);
    }

    public async Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GetStudentSubmissionDetailAsync(
        long assignmentId,
        long studentId,
        long actorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || studentId <= 0 || actorProfileId <= 0)
        {
            return FailureSubmission(
                "InvalidRequest",
                "A valid assignment, student and user profile are required.");
        }

        var (accessResult, summary) = await LoadSubmissionSummaryAsync(assignmentId, actorProfileId);
        if (summary is null)
        {
            return FailureSubmission(
                accessResult.ErrorCode ?? "InvalidRequest",
                accessResult.Description ?? string.Empty);
        }

        var detail = await _assignmentRepository.GetStudentSubmissionDetailAsync(assignmentId, studentId);

        return detail is null
            ? FailureSubmission("StudentNotFound", "The student could not be found.")
            : (OperationResult.Success(), detail);
    }

    public async Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GradeSubmissionAsync(
        long assignmentId,
        long submissionId,
        long actorProfileId,
        GradeSubmissionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || submissionId <= 0 || actorProfileId <= 0 || request is null)
        {
            return FailureSubmission(
                "InvalidRequest",
                "A valid assignment, submission and user profile are required.");
        }

        var (accessResult, summary) = await LoadSubmissionSummaryAsync(assignmentId, actorProfileId);
        if (summary is null)
        {
            return FailureSubmission(
                accessResult.ErrorCode ?? "InvalidRequest",
                accessResult.Description ?? string.Empty);
        }

        var detail = await _assignmentRepository.GetSubmissionDetailByIdAsync(assignmentId, submissionId);
        if (detail is null)
        {
            return FailureSubmission("SubmissionNotFound", "The submission could not be found.");
        }

        if (request.Grade < 0 || request.Grade > detail.MaxGrade ||
            decimal.Round(request.Grade, 2) != request.Grade)
        {
            return FailureSubmission(
                "InvalidGrade",
                "The grade must be greater than or equal 0, at most the maximum grade, and have at most two decimals.");
        }

        var feedback = string.IsNullOrWhiteSpace(request.Feedback)
            ? null
            : request.Feedback.Trim();

        if (feedback is not null && feedback.Length > 2000)
        {
            return FailureSubmission("InvalidRequest", "The feedback must be at most 2000 characters.");
        }

        if (!await _assignmentRepository.UpdateGradeAsync(
                submissionId, request.Grade, feedback, actorProfileId))
        {
            return FailureSubmission("SubmissionNotFound", "The submission could not be found.");
        }

        detail.Grade = request.Grade;
        detail.Feedback = feedback;
        detail.GradingState = AssignmentSubmissionGradingState.Graded;

        EnqueueSubmissionGradedEmail(submissionId);

        return (OperationResult.Success(), detail);
    }

    private async Task<(OperationResult Result, AssignmentSubmissionsSummaryDTO? Summary)> LoadSubmissionSummaryAsync(
        long assignmentId,
        long actorProfileId)
    {
        var summary = await _assignmentRepository.GetSubmissionSummaryAsync(assignmentId);
        if (summary is null)
        {
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);
        }

        return await _assignmentRepository.CanDoctorCreateAsync(summary.EnrolledSubjectId, actorProfileId)
            ? (OperationResult.Success(), summary)
            : (OperationResult.Failed(
                "NotAllowed", "You are not allowed to view the submissions of this assignment."), null);
    }

    private static AssignmentSubmissionCursorPosition ToCursorPosition(AssignmentSubmissionItemDTO item) =>
        item.SubmissionId.HasValue && item.SubmittedAtUtc.HasValue
            ? new AssignmentSubmissionCursorPosition
            {
                Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
                SubmittedAtUtc = item.SubmittedAtUtc.Value,
                SubmissionId = item.SubmissionId.Value
            }
            : new AssignmentSubmissionCursorPosition
            {
                Bucket = AssignmentSubmissionCursorPosition.NotSubmittedBucket,
                UserName = item.StudentName,
                StudentId = item.StudentId
            };

    private static (OperationResult Result, AssignmentResponseDTO? Assignment) Failure(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentInfoResponseDTO? Assignment) FailureInfo(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, IReadOnlyList<DoctorAssignmentListItemDTO>? Assignments) FailureList(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentPdfDataDTO? Data) FailureAssignmentPdf(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, SubjectPdfDataDTO? Data) FailureSubjectPdf(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentSubmissionsPageDTO? Page) FailureSubmissionsPage(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentSubmissionsKeysetPageDTO? Page) FailureSubmissionsKeysetPage(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentSubmissionDetailDTO? Submission) FailureSubmission(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    public async Task<(OperationResult Result, StudentSubmitAssignmentResponseDTO? Submission)> SubmitAssignmentAsync(
        long assignmentId,
        long studentId,
        StudentSubmitAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || studentId <= 0)
        {
            return FailureSubmit("InvalidRequest", "A valid assignment and student ID are required.");
        }

        if (string.IsNullOrWhiteSpace(request.UploadId))
        {
            return FailureSubmit("InvalidRequest", "A valid upload ID is required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailureSubmit("AssignmentNotFound", "The assignment could not be found.");
        }

        if (assignment.IsDeleted)
        {
            return FailureSubmit("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.IsAcceptedStudentAsync(assignment.SubjectOwnerId, studentId))
        {
            return FailureSubmit("NotAllowed", "You are not enrolled in this subject.");
        }

        if (DateTime.UtcNow >= assignment.DeadlineUtc)
        {
            return FailureSubmit("DeadlinePassed", "The submission deadline has passed.");
        }

        var existingSubmission = await _assignmentRepository.GetStudentSubmissionAsync(assignmentId, studentId);
        if (existingSubmission is not null)
        {
            return FailureSubmit("AlreadySubmitted", "You have already submitted this assignment. Use edit submission to modify your files.");
        }

        var uploadFolder = await _driveFolderRepository.GetByUploadIdAsync(request.UploadId.Trim());
        if (uploadFolder is null || uploadFolder.EnrolledSubjectId != assignment.SubjectOwnerId)
        {
            return FailureSubmit("UploadNotFound", "The upload session could not be found or does not belong to this subject.");
        }

        if (uploadFolder.Purpose != FolderPurpose.AssignmentAttachment)
        {
            return FailureSubmit("InvalidRequest", "This upload is not for assignment submissions.");
        }

        if (uploadFolder.IsUsed)
        {
            return FailureSubmit("UploadAlreadyUsed", "This upload has already been used for another submission.");
        }

        var subjectName = await _assignmentRepository.GetSubjectNameAsync(assignment.SubjectOwnerId);
        if (subjectName is null)
        {
            return FailureSubmit("SubjectNotFound", "The subject could not be found.");
        }

        var studentCardId = await _assignmentRepository.GetStudentCardIdAsync(studentId);
        if (string.IsNullOrWhiteSpace(studentCardId))
        {
            return FailureSubmit("NotAllowed", "Student profile not found.");
        }

        // The upload folder is already under submissions/pending-{uploadId}
        // Just rename it from "pending-{uploadId}" to "{uploadId}"
        var newFolderName = request.UploadId.Trim();
        var uploadFolderDriveId = uploadFolder.DriveFolderId;

        bool renamed;
        try
        {
            renamed = await _driveService.RenameAsync(uploadFolderDriveId, newFolderName, cancellationToken);
        }
        catch (Exception)
        {
            return FailureSubmit("UploadFailed", "The submission folder could not be renamed.");
        }

        if (!renamed)
        {
            return FailureSubmit("UploadFailed", "The submission folder could not be renamed.");
        }

        // Update the upload folder record to reflect the new name and mark as used
        uploadFolder.Name = newFolderName;
        uploadFolder.IsUsed = true;
        uploadFolder.Purpose = FolderPurpose.AssignmentSubmission;

        await _driveFolderRepository.UpdateAsync(uploadFolder);

        var submission = new AssignmentSubmission
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            FolderId = uploadFolder.DriveFolderId,
            SubmittedAtUtc = DateTime.UtcNow
        };

        try
        {
            await _assignmentRepository.CreateSubmissionAsync(submission);
        }
        catch (Exception)
        {
            return FailureSubmit("UploadFailed", "The submission could not be created.");
        }

        // Files are already in the correct folder (they move with the folder), just mark them as used
        var filesToMove = await _fileRecordRepository.GetByFolderAsync(uploadFolder.Id);
        if (filesToMove.Count == 0)
        {
            return FailureSubmit("InvalidRequest", "No files found in the upload session.");
        }

        foreach (var file in filesToMove)
        {
            file.Used = true;
        }

        await _fileRecordRepository.UpdateRangeAsync(filesToMove);

        var submissionFiles = await _assignmentRepository.GetSubmissionFilesAsync(submission.Id);
        var responseFiles = submissionFiles.Select(f => new AssignmentAttachmentResponseDTO
        {
            FileId = f.Id,
            FileName = f.FileName,
            SizeInBytes = f.SizeInBytes,
            MimeType = f.MimeType,
            UploadedAtUtc = f.UploadedAtUtc,
            WebViewLink = f.WebViewLink
        }).ToList();

        return (OperationResult.Success(), new StudentSubmitAssignmentResponseDTO
        {
            SubmissionId = submission.Id,
            AssignmentId = assignmentId,
            SubmittedAtUtc = submission.SubmittedAtUtc,
            Status = StudentAssignmentStatus.Submitted,
            Files = responseFiles
        });
    }

    public async Task<(OperationResult Result, StudentSubmitAssignmentResponseDTO? Submission)> EditSubmissionAsync(
        long assignmentId,
        long studentId,
        StudentEditSubmissionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || studentId <= 0)
        {
            return FailureSubmit("InvalidRequest", "A valid assignment and student ID are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailureSubmit("AssignmentNotFound", "The assignment could not be found.");
        }

        if (assignment.IsDeleted)
        {
            return FailureSubmit("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.IsAcceptedStudentAsync(assignment.SubjectOwnerId, studentId))
        {
            return FailureSubmit("NotAllowed", "You are not enrolled in this subject.");
        }

        if (DateTime.UtcNow >= assignment.DeadlineUtc)
        {
            return FailureSubmit("DeadlinePassed", "The submission deadline has passed.");
        }

        var existingSubmission = await _assignmentRepository.GetStudentSubmissionAsync(assignmentId, studentId);
        if (existingSubmission is null)
        {
            return FailureSubmit("SubmissionNotFound", "No submission found for this assignment. Please submit first.");
        }

        if (string.IsNullOrWhiteSpace(request.UploadId) && (request.FileIdsToRemove is null || request.FileIdsToRemove.Count == 0))
        {
            return FailureSubmit("InvalidRequest", "Either uploadId or fileIdsToRemove must be provided.");
        }

        if (!string.IsNullOrWhiteSpace(request.UploadId))
        {
            var uploadFolder = await _driveFolderRepository.GetByUploadIdAsync(request.UploadId.Trim());
            if (uploadFolder is null || uploadFolder.EnrolledSubjectId != assignment.SubjectOwnerId)
            {
                return FailureSubmit("UploadNotFound", "The upload session could not be found or does not belong to this subject.");
            }

            if (uploadFolder.Purpose != FolderPurpose.AssignmentAttachment)
            {
                return FailureSubmit("InvalidRequest", "This upload is not for assignment submissions.");
            }

            if (uploadFolder.IsUsed)
            {
                return FailureSubmit("UploadAlreadyUsed", "This upload has already been used for another submission.");
            }

            var submissionFolder = await _assignmentRepository.GetSubmissionFolderAsync(assignmentId, studentId);
            if (submissionFolder is null)
            {
                var subjectName = await _assignmentRepository.GetSubjectNameAsync(assignment.SubjectOwnerId);
                if (subjectName is null)
                {
                    return FailureSubmit("SubjectNotFound", "The subject could not be found.");
                }

                var studentCardId = await _assignmentRepository.GetStudentCardIdAsync(studentId);
                if (string.IsNullOrWhiteSpace(studentCardId))
                {
                    return FailureSubmit("NotAllowed", "Student profile not found.");
                }

                // The upload folder is already under submissions/pending-{uploadId}
                // Just rename it from "pending-{uploadId}" to "{uploadId}"
                var newFolderName = request.UploadId.Trim();
                var uploadFolderDriveId = uploadFolder.DriveFolderId;

                bool renamed;
                try
                {
                    renamed = await _driveService.RenameAsync(uploadFolderDriveId, newFolderName, cancellationToken);
                }
                catch (Exception)
                {
                    return FailureSubmit("UploadFailed", "The submission folder could not be renamed.");
                }

                if (!renamed)
                {
                    return FailureSubmit("UploadFailed", "The submission folder could not be renamed.");
                }

                // Update the upload folder record to reflect the new name and mark as used
                uploadFolder.Name = newFolderName;
                uploadFolder.IsUsed = true;
                uploadFolder.Purpose = FolderPurpose.AssignmentSubmission;

                await _driveFolderRepository.UpdateAsync(uploadFolder);

                // Update the submission's folder reference
                await _assignmentRepository.UpdateSubmissionFolderAsync(existingSubmission.Id, uploadFolder.DriveFolderId);

                submissionFolder = uploadFolder;
            }

            var filesToMove = await _fileRecordRepository.GetByFolderAsync(uploadFolder.Id);
            if (filesToMove.Count > 0)
            {
                // Files move with the folder in Google Drive, just mark them as used
                foreach (var file in filesToMove)
                {
                    file.Used = true;
                }

                await _fileRecordRepository.UpdateRangeAsync(filesToMove);
            }

            uploadFolder.IsUsed = true;
            await _driveFolderRepository.UpdateAsync(uploadFolder);
        }

        if (request.FileIdsToRemove != null && request.FileIdsToRemove.Count > 0)
        {
            await _assignmentRepository.DeleteSubmissionFilesAsync(existingSubmission.Id, request.FileIdsToRemove);
        }

        await _assignmentRepository.UpdateSubmissionTimestampAsync(existingSubmission.Id);

        var submissionFiles = await _assignmentRepository.GetSubmissionFilesAsync(existingSubmission.Id);
        var responseFiles = submissionFiles.Select(f => new AssignmentAttachmentResponseDTO
        {
            FileId = f.Id,
            FileName = f.FileName,
            SizeInBytes = f.SizeInBytes,
            MimeType = f.MimeType,
            UploadedAtUtc = f.UploadedAtUtc,
            WebViewLink = f.WebViewLink
        }).ToList();

        return (OperationResult.Success(), new StudentSubmitAssignmentResponseDTO
        {
            SubmissionId = existingSubmission.Id,
            AssignmentId = assignmentId,
            SubmittedAtUtc = existingSubmission.SubmittedAtUtc,
            Status = StudentAssignmentStatus.Submitted,
            Files = responseFiles
        });
    }

    public async Task<(OperationResult Result, StudentSubmissionStateDTO? State)> GetStudentSubmissionStateAsync(
        long assignmentId,
        long studentId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || studentId <= 0)
        {
            return (OperationResult.Failed(
                "InvalidRequest",
                "A valid assignment and student ID are required."), null);
        }

        var state = await _assignmentRepository.GetStudentSubmissionStateAsync(assignmentId, studentId);

        return state is null
            ? (OperationResult.Failed(
                "AssignmentNotFound",
                "The assignment could not be found."), null)
            : (OperationResult.Success(), state);
    }

    private static (OperationResult Result, StudentSubmitAssignmentResponseDTO? Submission) FailureSubmit(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    public async Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> GetAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorId <= 0)
        {
            return FailurePreference("InvalidRequest", "A valid assignment and doctor ID are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailurePreference("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId))
        {
            return FailurePreference("NotAllowed", "You are not allowed to view AI grading preferences for this assignment.");
        }

        var preference = await _assignmentRepository.GetByAssignmentIdAsync(assignmentId);
        if (preference is null)
        {
            return FailurePreference("NotFound", "No AI grading preference found for this assignment.");
        }

        var dto = new AssignmentAiGradingPreferenceResponseDTO
        {
            Id = preference.Id,
            AssignmentId = preference.AssignmentId,
            DoctorInstructions = preference.DoctorInstructions,
            ModelAnswerFileId = preference.ModelAnswerFileId,
            FileName = preference.ModelAnswerFile?.FileName,
            SizeInBytes = preference.ModelAnswerFile?.SizeInBytes ?? 0,
            WebViewLink = preference.ModelAnswerFile?.WebViewLink,
            MimeType = preference.ModelAnswerFile?.MimeType
        };

        return (OperationResult.Success(), dto);
    }

    public async Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> CreateOrUpdateAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CreateAiGradingPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorId <= 0 || request is null)
        {
            return FailurePreference("InvalidRequest", "A valid assignment, doctor ID, and request are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return FailurePreference("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId))
        {
            return FailurePreference("NotAllowed", "You are not allowed to manage AI grading preferences for this assignment.");
        }

        // Validate ModelAnswerFileId if provided
        if (request.ModelAnswerFileId.HasValue)
        {
            var fileExists = await _assignmentRepository.FileExistsAsync(request.ModelAnswerFileId.Value);
            if (!fileExists)
            {
                return FailurePreference("FileNotFound", "The specified model answer file does not exist.");
            }
        }

        // Validate DoctorInstructions length
        if (request.DoctorInstructions?.Length > 5000)
        {
            return FailurePreference("InvalidRequest", "Doctor instructions must be at most 5000 characters.");
        }

        var existing = await _assignmentRepository.GetByAssignmentIdAsync(assignmentId);
        AssignmentAiGradingPreference? saved;

        if (existing is null)
        {
            var preference = new AssignmentAiGradingPreference
            {
                AssignmentId = assignmentId,
                DoctorInstructions = string.IsNullOrWhiteSpace(request.DoctorInstructions) ? null : request.DoctorInstructions.Trim(),
                ModelAnswerFileId = request.ModelAnswerFileId
            };
            saved = await _assignmentRepository.CreateAsync(preference);
        }
        else
        {
            existing.DoctorInstructions = string.IsNullOrWhiteSpace(request.DoctorInstructions) ? null : request.DoctorInstructions.Trim();
            existing.ModelAnswerFileId = request.ModelAnswerFileId;
            saved = await _assignmentRepository.UpdateAsync(existing);
        }

        if (saved is null)
        {
            return FailurePreference("Error", "Failed to save AI grading preference.");
        }

        var dto = new AssignmentAiGradingPreferenceResponseDTO
        {
            Id = saved.Id,
            AssignmentId = saved.AssignmentId,
            DoctorInstructions = saved.DoctorInstructions,
            ModelAnswerFileId = saved.ModelAnswerFileId
        };

        return (OperationResult.Success(), dto);
    }

    public async Task<OperationResult> DeleteAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorId <= 0)
        {
            return OperationResult.Failed("InvalidRequest", "A valid assignment and doctor ID are required.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            return OperationResult.Failed("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId))
        {
            return OperationResult.Failed("NotAllowed", "You are not allowed to delete AI grading preferences for this assignment.");
        }

        var deleted = await _assignmentRepository.DeleteAsync(assignmentId);
        if (!deleted)
        {
            return OperationResult.Failed("NotFound", "No AI grading preference found for this assignment.");
        }

        return OperationResult.Success();
    }

    // AI Grading Job methods (internal + API)
    public async Task<AssignmentAiGradingJob?> CreateJobAsync(long assignmentId)
    {
        if (assignmentId <= 0)
        {
            throw new ArgumentException("A valid assignment ID is required.", nameof(assignmentId));
        }

        var hasIncompleteJob = await _assignmentRepository.HasIncompleteJobAsync(assignmentId);
        if (hasIncompleteJob)
        {
            return null;
        }

        return await _assignmentRepository.CreateJobAsync(assignmentId);
    }

    public async Task<bool> UpdateJobAsync(long jobId, int status, int submissionGradesCount, string? errorMessage)
    {
        if (jobId <= 0)
        {
            return false;
        }

        var job = await _assignmentRepository.GetJobAsync(jobId);
        if (job is null)
        {
            return false;
        }

        job.Status = (AiGradingJobStatus)status;
        job.SubmissionGradesCount = submissionGradesCount;
        job.ErrorMessage = errorMessage;

        return await _assignmentRepository.UpdateJobAsync(job);
    }

    public async Task<(OperationResult Result, AssignmentAiGradingJobResponseDTO? Job)> GetJobStatusAsync(
        long jobId,
        long doctorId,
        CancellationToken cancellationToken = default)
    {
        if (jobId <= 0 || doctorId <= 0)
        {
            return FailureJob("InvalidRequest", "A valid job ID and doctor ID are required.");
        }

        var job = await _assignmentRepository.GetJobAsync(jobId);
        if (job is null)
        {
            return FailureJob("JobNotFound", "The grading job could not be found.");
        }

        var assignment = await _assignmentRepository.GetByIdAsync(job.AssignmentId);
        if (assignment is null)
        {
            return FailureJob("AssignmentNotFound", "The assignment could not be found.");
        }

        if (!await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId))
        {
            return FailureJob("NotAllowed", "You are not allowed to view this grading job.");
        }

        var dto = new AssignmentAiGradingJobResponseDTO
        {
            Id = job.Id,
            AssignmentId = job.AssignmentId,
            Status = (int)job.Status,
            CreatedAtUtc = job.CreatedAtUtc,
            SubmissionGradesCount = job.SubmissionGradesCount,
            ErrorMessage = job.ErrorMessage
        };

        return (OperationResult.Success(), dto);
    }

    private static (OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference) FailurePreference(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    private static (OperationResult Result, AssignmentAiGradingJobResponseDTO? Job) FailureJob(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);

    // AI Grading Job internal wrappers
    public async Task<bool> ClaimJobAsync(long jobId)
    {
        if (jobId <= 0)
        {
            return false;
        }

        var job = await _assignmentRepository.GetJobAsync(jobId);
        if (job is null)
        {
            return false;
        }

        job.Status = AiGradingJobStatus.Pending;
        return await _assignmentRepository.UpdateJobAsync(job);
    }

    public async Task<bool> CompleteJobAsync(long jobId, int count)
    {
        if (jobId <= 0)
        {
            return false;
        }

        var job = await _assignmentRepository.GetJobAsync(jobId);
        if (job is null)
        {
            return false;
        }

        job.Status = AiGradingJobStatus.Completed;
        job.SubmissionGradesCount = count;
        return await _assignmentRepository.UpdateJobAsync(job);
    }

    public async Task<bool> FailJobAsync(long jobId, string errorMessage)
    {
        if (jobId <= 0)
        {
            return false;
        }

        var job = await _assignmentRepository.GetJobAsync(jobId);
        if (job is null)
        {
            return false;
        }

        job.Status = AiGradingJobStatus.Failed;
        job.ErrorMessage = errorMessage;
        return await _assignmentRepository.UpdateJobAsync(job);
    }
}
