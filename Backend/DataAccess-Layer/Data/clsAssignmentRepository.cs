using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsAssignmentRepository : IAssignmentRepository
{
    private readonly ApplicationDbContext _context;

    public clsAssignmentRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> CanDoctorCreateAsync(long enrolledSubjectId, long doctorId) =>
        await _context.EnrolledSubjects
            .AnyAsync(x => x.Id == enrolledSubjectId && x.DoctorId == doctorId) ||
        await _context.SubjectDoctorMembers
            .AnyAsync(x => x.EnrolledSubjectId == enrolledSubjectId && x.DoctorId == doctorId);

    public Task<bool> IsLeaderAsync(long enrolledSubjectId, long studentId) =>
        _context.SubjectLeaders
            .AnyAsync(x => x.EnrolledSubjectId == enrolledSubjectId && x.StudentId == studentId);

    public Task<string?> GetSubjectNameAsync(long enrolledSubjectId) =>
        _context.EnrolledSubjects
            .Where(x => x.Id == enrolledSubjectId)
            .Select(x => x.Subject!.Name)
            .FirstOrDefaultAsync();

    public Task<bool> IsEnrolledSubjectActiveAsync(long enrolledSubjectId) =>
        _context.EnrolledSubjects
            .AnyAsync(x => x.Id == enrolledSubjectId && !x.Subject!.IsDeleted);

    public Task<bool> NameExistsAsync(long enrolledSubjectId, string name) =>
        _context.Assignments
            .AnyAsync(x => x.SubjectOwnerId == enrolledSubjectId &&
                           x.Name == name &&
                           !x.IsDeleted);

    public async Task<(AssignmentResponseDTO? Assignment, bool DuplicateName)> CreateAsync(
        Assignment assignment,
        long? driveFolderRowIdToMarkUsed)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        if (driveFolderRowIdToMarkUsed.HasValue)
        {
            var updatedRows = await _context.DriveFolders
                .Where(x => x.Id == driveFolderRowIdToMarkUsed.Value && !x.IsUsed)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.IsUsed, true)
                    .SetProperty(x => x.Name, assignment.Name));

            if (updatedRows == 0)
            {
                await transaction.RollbackAsync();
                return (null, false);
            }

            await _context.FileRecords
                .Where(x => x.DriveFolderId == driveFolderRowIdToMarkUsed.Value)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.Used, true));
        }

        _context.Assignments.Add(assignment);

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateKeyViolation(ex))
        {
            await transaction.RollbackAsync();
            return (null, true);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return (await BuildResponseAsync(assignment), false);
    }

    private static bool IsDuplicateKeyViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };

    public async Task<bool> SoftDeleteAsync(long assignmentId)
    {
        var assignment = await _context.Assignments
            .FirstOrDefaultAsync(x => x.Id == assignmentId && !x.IsDeleted);

        if (assignment is null)
        {
            return false;
        }

        assignment.IsDeleted = true;
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<IReadOnlyList<AssignmentFileResponseDTO>> GetFilesByFolderAsync(long driveFolderId) =>
        await _context.FileRecords
            .Where(x => x.DriveFolderId == driveFolderId)
            .OrderBy(x => x.Id)
            .Select(x => new AssignmentFileResponseDTO
            {
                FileId = x.Id,
                FileName = x.FileName,
                SizeInBytes = x.SizeInBytes,
                WebViewLink = x.WebViewLink
            })
            .ToListAsync();

    public Task<Assignment?> GetByIdAsync(long id) =>
        _context.Assignments.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

    public async Task<AssignmentResponseDTO?> GetResponseByIdAsync(long id)
    {
        var assignment = await _context.Assignments.FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        return assignment is null ? null : await BuildResponseAsync(assignment);
    }

    public async Task<AssignmentInfoResponseDTO?> GetInfoByIdAsync(long assignmentId)
    {
        var row = await _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted && !x.EnrolledSubject!.Subject!.IsDeleted)
            .Select(x => new
            {
                Info = new AssignmentInfoResponseDTO
                {
                    Id = x.Id,
                    EnrolledSubjectId = x.SubjectOwnerId,
                    Name = x.Name,
                    Description = x.Description,
                    SubmissionType = x.SubmissionType,
                    MaxGrade = x.MaxGrade,
                    DeadlineUtc = x.DeadlineUtc,
                    GradingStatus = !x.Submissions.Any()
                        ? AssignmentGradingStatus.NoSubmissions
                        : x.Submissions.All(submission => submission.Grade != null)
                            ? AssignmentGradingStatus.Graded
                            : AssignmentGradingStatus.InGrade
                },
                x.DriveFolderId
            })
            .FirstOrDefaultAsync();

        if (row is null)
        {
            return null;
        }

        if (row.DriveFolderId.HasValue)
        {
            row.Info.Attachments = await _context.FileRecords
                .Where(file => file.DriveFolderId == row.DriveFolderId.Value)
                .OrderBy(file => file.Id)
                .Select(file => new AssignmentAttachmentResponseDTO
                {
                    FileId = file.Id,
                    FileName = file.FileName,
                    SizeInBytes = file.SizeInBytes,
                    MimeType = file.MimeType,
                    UploadedAtUtc = file.UploadedAtUtc,
                    WebViewLink = file.WebViewLink
                })
                .ToListAsync();
        }

        return row.Info;
    }

    public async Task<IReadOnlyList<DoctorAssignmentListItemDTO>?> GetListByEnrolledSubjectAsync(
        long enrolledSubjectId)
    {
        if (!await _context.EnrolledSubjects
                .AnyAsync(x => x.Id == enrolledSubjectId && !x.Subject!.IsDeleted))
        {
            return null;
        }

        return await _context.Assignments
            .Where(x => x.SubjectOwnerId == enrolledSubjectId && !x.IsDeleted)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new DoctorAssignmentListItemDTO
            {
                AssignmentId = x.Id,
                Name = x.Name,
                SubmissionType = x.SubmissionType,
                DeadlineUtc = x.DeadlineUtc,
                MaxGrade = x.MaxGrade,
                SubmittedStudentsCount = x.Submissions.Count(),
                AcceptedStudentsCount = _context.StudentSubjectEnrollments
                    .Count(enrollment => enrollment.SubjectOwnerId == x.SubjectOwnerId && enrollment.IsAccepted),
                GradingStatus = !x.Submissions.Any()
                    ? AssignmentGradingStatus.NoSubmissions
                    : x.Submissions.All(submission => submission.Grade != null)
                        ? AssignmentGradingStatus.Graded
                        : AssignmentGradingStatus.InGrade
            })
            .ToListAsync();
    }

    public Task<AssignmentNotificationDTO?> GetNotificationInfoAsync(long assignmentId) =>
        _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted && !x.EnrolledSubject!.Subject!.IsDeleted)
            .Select(x => new AssignmentNotificationDTO
            {
                AssignmentId = x.Id,
                EnrolledSubjectId = x.SubjectOwnerId,
                SubjectName = x.EnrolledSubject!.Subject!.Name,
                Name = x.Name,
                Description = x.Description,
                SubmissionType = x.SubmissionType,
                MaxGrade = x.MaxGrade,
                DeadlineUtc = x.DeadlineUtc
            })
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<string>> GetConfirmedAcceptedStudentEmailsAsync(long enrolledSubjectId) =>
        await _context.StudentSubjectEnrollments
            .Where(x => x.SubjectOwnerId == enrolledSubjectId &&
                        x.IsAccepted &&
                        x.Student!.User!.EmailConfirmed &&
                        x.Student.User.Email != null &&
                        x.Student.User.Email != string.Empty)
            .Select(x => x.Student!.User!.Email!)
            .Distinct()
            .ToListAsync();

    public Task<AssignmentSubmissionsSummaryDTO?> GetSubmissionSummaryAsync(long assignmentId) =>
        _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted && !x.EnrolledSubject!.Subject!.IsDeleted)
            .Select(x => new AssignmentSubmissionsSummaryDTO
            {
                EnrolledSubjectId = x.SubjectOwnerId,
                TotalStudents = _context.StudentSubjectEnrollments
                    .Count(enrollment => enrollment.SubjectOwnerId == x.SubjectOwnerId && enrollment.IsAccepted),
                SubmittedCount = _context.AssignmentSubmissions
                    .Count(submission => submission.AssignmentId == x.Id &&
                        _context.StudentSubjectEnrollments.Any(enrollment =>
                            enrollment.SubjectOwnerId == x.SubjectOwnerId &&
                            enrollment.IsAccepted &&
                            enrollment.StudentId == submission.StudentId)),
                GradedCount = _context.AssignmentSubmissions
                    .Count(submission => submission.AssignmentId == x.Id &&
                        submission.Grade != null &&
                        _context.StudentSubjectEnrollments.Any(enrollment =>
                            enrollment.SubjectOwnerId == x.SubjectOwnerId &&
                            enrollment.IsAccepted &&
                            enrollment.StudentId == submission.StudentId))
            })
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<AssignmentSubmissionItemDTO>> GetSubmissionsPageAsync(
        long assignmentId,
        long enrolledSubjectId,
        int skip,
        int take) =>
        await OrderSubmissionRows(SubmissionRows(assignmentId, enrolledSubjectId))
            .Skip(skip)
            .Take(take)
            .ToListAsync();

    public async Task<IReadOnlyList<AssignmentSubmissionItemDTO>> GetSubmissionsPageAfterAsync(
        long assignmentId,
        long enrolledSubjectId,
        AssignmentSubmissionCursorPosition? position,
        int take)
    {
        var rows = SubmissionRows(assignmentId, enrolledSubjectId);

        if (position is not null)
        {
            rows = position.Bucket == AssignmentSubmissionCursorPosition.SubmittedBucket
                ? rows.Where(x => x.SubmittedAtUtc == null ||
                    (x.SubmittedAtUtc < position.SubmittedAtUtc ||
                     (x.SubmittedAtUtc == position.SubmittedAtUtc && x.SubmissionId < position.SubmissionId)))
                : rows.Where(x => x.SubmittedAtUtc == null &&
                    (string.Compare(x.StudentName, position.UserName) > 0 ||
                     (string.Compare(x.StudentName, position.UserName) == 0 && x.StudentId > position.StudentId)));
        }

        return await OrderSubmissionRows(rows).Take(take).ToListAsync();
    }

    private IQueryable<AssignmentSubmissionItemDTO> SubmissionRows(long assignmentId, long enrolledSubjectId) =>
        from enrollment in _context.StudentSubjectEnrollments
        join submission in _context.AssignmentSubmissions
            on new { AssignmentId = assignmentId, StudentId = enrollment.StudentId }
            equals new { submission.AssignmentId, submission.StudentId }
            into submissions
        from submission in submissions.DefaultIfEmpty()
        where enrollment.SubjectOwnerId == enrolledSubjectId && enrollment.IsAccepted
        select new AssignmentSubmissionItemDTO
        {
            StudentId = enrollment.StudentId,
            StudentName = enrollment.Student!.User!.UserName ?? string.Empty,
            StudentCardId = enrollment.Student!.StudentCardId,
            SubmissionId = submission == null ? null : (long?)submission.Id,
            SubmittedAtUtc = submission == null ? null : (DateTime?)submission.SubmittedAtUtc,
            Grade = submission == null ? null : submission.Grade,
            GradingState = submission == null
                ? AssignmentSubmissionGradingState.NotSubmitted
                : submission.Grade == null
                    ? AssignmentSubmissionGradingState.ToGrade
                    : AssignmentSubmissionGradingState.Graded
        };

    private static IOrderedQueryable<AssignmentSubmissionItemDTO> OrderSubmissionRows(
        IQueryable<AssignmentSubmissionItemDTO> rows) =>
        rows.OrderBy(x => x.SubmittedAtUtc == null)
            .ThenByDescending(x => x.SubmittedAtUtc)
            .ThenByDescending(x => x.SubmissionId)
            .ThenBy(x => x.StudentName)
            .ThenBy(x => x.StudentId);

    public async Task<AssignmentSubmissionDetailDTO?> GetSubmissionDetailByIdAsync(
        long assignmentId,
        long submissionId)
    {
        var detail = await SubmissionDetailRows(assignmentId)
            .Where(x => x.SubmissionId == submissionId)
            .FirstOrDefaultAsync();

        return detail is null ? null : await AttachFilesAsync(detail);
    }

    public async Task<AssignmentSubmissionDetailDTO?> GetStudentSubmissionDetailAsync(
        long assignmentId,
        long studentId)
    {
        var detail = await SubmissionDetailRows(assignmentId)
            .Where(x => x.StudentId == studentId)
            .FirstOrDefaultAsync();

        return detail is null ? null : await AttachFilesAsync(detail);
    }

    public async Task<bool> UpdateGradeAsync(
        long submissionId,
        decimal grade,
        string? feedback,
        long doctorId) =>
        await _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId && !x.Assignment!.IsDeleted)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Grade, grade)
                .SetProperty(x => x.Feedback, feedback)
                .SetProperty(x => x.DoctorId, doctorId)) > 0;

    public Task<SubmissionGradedNotificationDTO?> GetSubmissionGradedNotificationAsync(long submissionId) =>
        _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId &&
                        !x.Assignment!.IsDeleted &&
                        !x.Assignment!.EnrolledSubject!.Subject!.IsDeleted &&
                        x.Student!.User!.EmailConfirmed &&
                        x.Student.User.Email != null &&
                        x.Student.User.Email != string.Empty)
            .Select(x => new SubmissionGradedNotificationDTO
            {
                SubmissionId = x.Id,
                StudentEmail = x.Student!.User!.Email!,
                StudentName = x.Student.User.UserName ?? string.Empty,
                SubjectName = x.Assignment!.EnrolledSubject!.Subject!.Name,
                AssignmentName = x.Assignment.Name,
                Grade = x.Grade ?? 0m,
                MaxGrade = x.Assignment.MaxGrade,
                Feedback = x.Feedback
            })
            .FirstOrDefaultAsync();

    private IQueryable<AssignmentSubmissionDetailDTO> SubmissionDetailRows(long assignmentId) =>
        from assignment in _context.Assignments
        join enrollment in _context.StudentSubjectEnrollments
            on assignment.SubjectOwnerId equals enrollment.SubjectOwnerId
        join submission in _context.AssignmentSubmissions
            on new { AssignmentId = assignment.Id, enrollment.StudentId }
            equals new { submission.AssignmentId, submission.StudentId }
            into submissions
        from submission in submissions.DefaultIfEmpty()
        where assignment.Id == assignmentId &&
              !assignment.IsDeleted &&
              !assignment.EnrolledSubject!.Subject!.IsDeleted &&
              enrollment.IsAccepted
        select new AssignmentSubmissionDetailDTO
        {
            StudentId = enrollment.StudentId,
            StudentName = enrollment.Student!.User!.UserName ?? string.Empty,
            StudentCardId = enrollment.Student!.StudentCardId,
            SubjectName = assignment.EnrolledSubject!.Subject!.Name,
            AssignmentName = assignment.Name,
            SubmissionId = submission == null ? null : (long?)submission.Id,
            SubmittedAtUtc = submission == null ? null : (DateTime?)submission.SubmittedAtUtc,
            Grade = submission == null ? null : submission.Grade,
            Feedback = submission == null ? null : submission.Feedback,
            GradingState = submission == null
                ? AssignmentSubmissionGradingState.NotSubmitted
                : submission.Grade == null
                    ? AssignmentSubmissionGradingState.ToGrade
                    : AssignmentSubmissionGradingState.Graded,
            EnrolledSubjectId = assignment.SubjectOwnerId,
            MaxGrade = assignment.MaxGrade,
            DriveFolderId = submission == null ? null : submission.FolderId
        };

    private async Task<AssignmentSubmissionDetailDTO> AttachFilesAsync(
        AssignmentSubmissionDetailDTO detail)
    {
        if (string.IsNullOrEmpty(detail.DriveFolderId))
        {
            return detail;
        }

        detail.Files = await _context.FileRecords
            .Where(file => file.DriveFolder!.DriveFolderId == detail.DriveFolderId)
            .OrderBy(file => file.Id)
            .Select(file => new AssignmentAttachmentResponseDTO
            {
                FileId = file.Id,
                FileName = file.FileName,
                SizeInBytes = file.SizeInBytes,
                MimeType = file.MimeType,
                UploadedAtUtc = file.UploadedAtUtc,
                WebViewLink = file.WebViewLink
            })
            .ToListAsync();

        return detail;
    }

    public async Task<AssignmentResponseDTO?> UpdateAsync(Assignment assignment, decimal? clampGradesTo)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        try
        {
            if (clampGradesTo.HasValue)
            {
                await _context.AssignmentSubmissions
                    .Where(x => x.AssignmentId == assignment.Id &&
                                x.Grade != null &&
                                x.Grade > clampGradesTo.Value)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.Grade, clampGradesTo.Value));
            }

            _context.Assignments.Update(assignment);
            await _context.SaveChangesAsync();

            if (assignment.DriveFolderId.HasValue)
            {
                await _context.FileRecords
                    .Where(x => x.DriveFolderId == assignment.DriveFolderId.Value)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.Used, true));
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        return await BuildResponseAsync(assignment);
    }

    public Task<FileRecord?> GetFileAsync(long assignmentId, long fileId) =>
        _context.FileRecords
            .Where(f => f.Id == fileId &&
                        _context.Assignments.Any(a => a.Id == assignmentId &&
                                                      !a.IsDeleted &&
                                                      a.DriveFolderId == f.DriveFolderId))
            .FirstOrDefaultAsync();

    public Task<bool> FileExistsAsync(long fileId) =>
        _context.FileRecords.AnyAsync(f => f.Id == fileId);

    public async Task<bool> SetDriveFolderAsync(long assignmentId, long? driveFolderId) =>
        await _context.Assignments
            .Where(x => x.Id == assignmentId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.DriveFolderId, driveFolderId)) > 0;

    public Task<FileDownloadContextDTO?> GetAssignmentFileForDownloadAsync(
        long enrolledSubjectId,
        long fileId) =>
        (from file in _context.FileRecords
         join folder in _context.DriveFolders on file.DriveFolderId equals folder.Id
         join assignment in _context.Assignments on folder.Id equals assignment.DriveFolderId
         join enrolledSubject in _context.EnrolledSubjects on assignment.SubjectOwnerId equals enrolledSubject.Id
         where file.Id == fileId &&
               folder.EnrolledSubjectId == enrolledSubjectId &&
               folder.Purpose == FolderPurpose.AssignmentAttachment &&
               !assignment.IsDeleted &&
               !enrolledSubject.Subject!.IsDeleted
         select new FileDownloadContextDTO
         {
             FileId = file.Id,
             DriveFileId = file.DriveFileId,
             FileName = file.FileName,
             MimeType = file.MimeType,
             EnrolledSubjectId = folder.EnrolledSubjectId
         })
        .FirstOrDefaultAsync();

    public Task<SubmissionAccessDTO?> GetSubmissionAccessAsync(long submissionId) =>
        (from submission in _context.AssignmentSubmissions
         join assignment in _context.Assignments on submission.AssignmentId equals assignment.Id
         join enrolledSubject in _context.EnrolledSubjects on assignment.SubjectOwnerId equals enrolledSubject.Id
         where submission.Id == submissionId &&
               !assignment.IsDeleted &&
               !enrolledSubject.Subject!.IsDeleted
         select new SubmissionAccessDTO
         {
             SubmissionId = submission.Id,
             StudentId = submission.StudentId,
             EnrolledSubjectId = assignment.SubjectOwnerId
         })
        .FirstOrDefaultAsync();

    public Task<FileDownloadContextDTO?> GetSubmissionFileAsync(long submissionId, long fileId) =>
        (from file in _context.FileRecords
         join folder in _context.DriveFolders on file.DriveFolderId equals folder.Id
         join submission in _context.AssignmentSubmissions on folder.DriveFolderId equals submission.FolderId
         where file.Id == fileId &&
               submission.Id == submissionId &&
               !submission.Assignment!.IsDeleted
         select new FileDownloadContextDTO
         {
             FileId = file.Id,
             DriveFileId = file.DriveFileId,
             FileName = file.FileName,
             MimeType = file.MimeType,
             EnrolledSubjectId = submission.Assignment!.SubjectOwnerId
         })
        .FirstOrDefaultAsync();

    public Task<bool> IsAcceptedStudentAsync(long enrolledSubjectId, long studentId) =>
        _context.StudentSubjectEnrollments
            .AnyAsync(x => x.SubjectOwnerId == enrolledSubjectId &&
                           x.StudentId == studentId &&
                           x.IsAccepted);

    public async Task<IReadOnlyList<StudentAssignmentListItemDTO>> GetStudentAssignmentsAsync(
        long studentId,
        string? assignmentName,
        long? enrolledSubjectId,
        StudentAssignmentStatus? status)
    {
        var query = from enrollment in _context.StudentSubjectEnrollments
                    join assignment in _context.Assignments
                        on enrollment.SubjectOwnerId equals assignment.SubjectOwnerId
                    join subject in _context.Subjects
                        on assignment.EnrolledSubject!.SubjectId equals subject.Id
                    join enrolledSubject in _context.EnrolledSubjects
                        on assignment.SubjectOwnerId equals enrolledSubject.Id
                    where enrollment.StudentId == studentId &&
                          enrollment.IsAccepted &&
                          !assignment.IsDeleted &&
                          !subject.IsDeleted &&
                          !enrolledSubject.Subject!.IsDeleted
                    select new
                    {
                        Assignment = assignment,
                        EnrolledSubject = enrolledSubject,
                        Subject = subject
                    };

        if (!string.IsNullOrWhiteSpace(assignmentName))
        {
            var nameFilter = assignmentName.Trim();
            query = query.Where(x => x.Assignment.Name.Contains(nameFilter));
        }

        if (enrolledSubjectId.HasValue)
        {
            query = query.Where(x => x.EnrolledSubject.Id == enrolledSubjectId.Value);
        }

        var results = await query
            .OrderByDescending(x => x.Assignment.DeadlineUtc)
            .ThenByDescending(x => x.Assignment.Id)
            .ToListAsync();

        var assignmentIds = results.Select(x => x.Assignment.Id).ToList();
        
        var submissions = await _context.AssignmentSubmissions
            .Where(s => assignmentIds.Contains(s.AssignmentId) && s.StudentId == studentId)
            .ToDictionaryAsync(s => s.AssignmentId);

        var dtos = new List<StudentAssignmentListItemDTO>();
        foreach (var item in results)
        {
            var submission = submissions.TryGetValue(item.Assignment.Id, out var sub) ? sub : null;
            
            StudentAssignmentStatus itemStatus;
            if (submission == null)
            {
                itemStatus = StudentAssignmentStatus.ToDo;
            }
            else if (submission.Grade.HasValue)
            {
                itemStatus = StudentAssignmentStatus.Graded;
            }
            else
            {
                itemStatus = StudentAssignmentStatus.Submitted;
            }

            if (status.HasValue && itemStatus != status.Value)
            {
                continue;
            }

            var dto = new StudentAssignmentListItemDTO
            {
                AssignmentId = item.Assignment.Id,
                EnrolledSubjectId = item.EnrolledSubject.Id,
                AssignmentName = item.Assignment.Name,
                SubjectName = item.Subject.Name,
                DeadlineUtc = item.Assignment.DeadlineUtc,
                MaxGrade = item.Assignment.MaxGrade,
                Status = itemStatus,
                Grade = submission?.Grade,
                Feedback = submission?.Feedback,
                CreatedAtUtc = item.Assignment.CreatedAtUtc
            };

            if (submission != null && !string.IsNullOrEmpty(submission.FolderId))
            {
                dto.SubmissionAttachments = await _context.FileRecords
                    .Where(f => f.DriveFolder!.DriveFolderId == submission.FolderId)
                    .OrderBy(f => f.Id)
                    .Select(f => new AssignmentAttachmentResponseDTO
                    {
                        FileId = f.Id,
                        FileName = f.FileName,
                        SizeInBytes = f.SizeInBytes,
                        MimeType = f.MimeType,
                        UploadedAtUtc = f.UploadedAtUtc,
                        WebViewLink = f.WebViewLink
                    })
                    .ToListAsync();
            }

            dtos.Add(dto);
        }

        return dtos;
    }

    public async Task<StudentAssignmentInfoDTO?> GetStudentAssignmentInfoAsync(long assignmentId, long studentId)
    {
        var assignment = await _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted)
            .Include(x => x.AddedDoctor).ThenInclude(d => d.User)
            .Include(x => x.AddedLeader).ThenInclude(l => l.User)
            .Select(x => new
            {
                Assignment = x,
                Subject = x.EnrolledSubject!.Subject,
                AddedDoctor = x.AddedDoctor != null ? new { x.AddedDoctor.Id, x.AddedDoctor.User } : null,
                AddedLeader = x.AddedLeader != null ? new { x.AddedLeader.Id, x.AddedLeader.User } : null,
                DriveFolderId = x.DriveFolderId
            })
            .FirstOrDefaultAsync();

        if (assignment is null)
        {
            return null;
        }

        var isAccepted = await _context.StudentSubjectEnrollments
            .AnyAsync(x => x.SubjectOwnerId == assignment.Assignment.SubjectOwnerId &&
                           x.StudentId == studentId &&
                           x.IsAccepted);

        if (!isAccepted)
        {
            return null;
        }

        string createdBy = string.Empty;
        if (assignment.AddedDoctor != null && assignment.AddedDoctor.User != null)
        {
            createdBy = assignment.AddedDoctor.User.UserName ?? string.Empty;
        }
        else if (assignment.AddedLeader != null && assignment.AddedLeader.User != null)
        {
            createdBy = assignment.AddedLeader.User.UserName ?? string.Empty;
        }

        var dto = new StudentAssignmentInfoDTO
        {
            AssignmentId = assignment.Assignment.Id,
            AssignmentName = assignment.Assignment.Name,
            SubjectName = assignment.Subject!.Name,
            CreatedBy = createdBy,
            Description = assignment.Assignment.Description,
            SubmissionType = assignment.Assignment.SubmissionType,
            MaxGrade = assignment.Assignment.MaxGrade,
            DeadlineUtc = assignment.Assignment.DeadlineUtc
        };

        if (assignment.DriveFolderId.HasValue)
        {
            dto.Attachments = await _context.FileRecords
                .Where(f => f.DriveFolderId == assignment.DriveFolderId.Value)
                .OrderBy(f => f.Id)
                .Select(f => new AssignmentAttachmentResponseDTO
                {
                    FileId = f.Id,
                    FileName = f.FileName,
                    SizeInBytes = f.SizeInBytes,
                    MimeType = f.MimeType,
                    UploadedAtUtc = f.UploadedAtUtc,
                    WebViewLink = f.WebViewLink
                })
                .ToListAsync();
        }

        return dto;
    }

    public async Task<AssignmentSubmission?> GetStudentSubmissionAsync(long assignmentId, long studentId)
    {
        return await _context.AssignmentSubmissions
            .Where(x => x.AssignmentId == assignmentId && x.StudentId == studentId)
            .FirstOrDefaultAsync();
    }

    public async Task<StudentSubmissionStateDTO?> GetStudentSubmissionStateAsync(
        long assignmentId,
        long studentId)
    {
        if (assignmentId <= 0 || studentId <= 0)
        {
            return null;
        }

        var assignment = await _context.Assignments
            .AsNoTracking()
            .Where(x => x.Id == assignmentId &&
                        !x.IsDeleted &&
                        !x.EnrolledSubject!.Subject!.IsDeleted)
            .Select(x => new
            {
                x.Id,
                EnrolledSubjectId = x.SubjectOwnerId
            })
            .FirstOrDefaultAsync();

        if (assignment is null)
        {
            return null;
        }

        var isAccepted = await _context.StudentSubjectEnrollments
            .AnyAsync(x => x.SubjectOwnerId == assignment.EnrolledSubjectId &&
                           x.StudentId == studentId &&
                           x.IsAccepted);

        if (!isAccepted)
        {
            return null;
        }

        var state = new StudentSubmissionStateDTO
        {
            AssignmentId = assignment.Id,
            EnrolledSubjectId = assignment.EnrolledSubjectId,
            GradingState = AssignmentSubmissionGradingState.NotSubmitted
        };

        var submission = await _context.AssignmentSubmissions
            .AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId && x.StudentId == studentId)
            .FirstOrDefaultAsync();

        if (submission is null)
        {
            return state;
        }

        state.SubmissionId = submission.Id;
        state.SubmittedAtUtc = submission.SubmittedAtUtc;
        state.Grade = submission.Grade;
        state.Feedback = string.IsNullOrWhiteSpace(submission.Feedback)
            ? null
            : submission.Feedback.Trim();
        state.GradingState = submission.Grade.HasValue
            ? AssignmentSubmissionGradingState.Graded
            : AssignmentSubmissionGradingState.ToGrade;

        if (!string.IsNullOrEmpty(submission.FolderId))
        {
            state.Files = await _context.FileRecords
                .Where(f => f.DriveFolder!.DriveFolderId == submission.FolderId)
                .OrderBy(f => f.Id)
                .Select(f => new AssignmentAttachmentResponseDTO
                {
                    FileId = f.Id,
                    FileName = f.FileName,
                    SizeInBytes = f.SizeInBytes,
                    MimeType = f.MimeType,
                    UploadedAtUtc = f.UploadedAtUtc,
                    WebViewLink = f.WebViewLink
                })
                .ToListAsync();
        }

        return state;
    }

    public async Task<DriveFolder?> GetSubmissionFolderAsync(long assignmentId, long studentId)
    {
        var submission = await GetStudentSubmissionAsync(assignmentId, studentId);
        if (submission is null)
        {
            return null;
        }

        return await _context.DriveFolders
            .Where(x => x.DriveFolderId == submission.FolderId)
            .FirstOrDefaultAsync();
    }

    public async Task<DriveFolder> CreateSubmissionFolderAsync(long assignmentId, long studentId, string uploadId, string driveFolderId)
    {
        var assignment = await _context.Assignments
            .Where(x => x.Id == assignmentId)
            .Select(x => new { x.SubjectOwnerId, x.Name, x.EnrolledSubject })
            .FirstOrDefaultAsync();

        if (assignment is null)
        {
            throw new InvalidOperationException("Assignment not found");
        }

        var student = await _context.Students
            .Where(x => x.Id == studentId)
            .Select(x => new { x.StudentCardId, x.UserId })
            .FirstOrDefaultAsync();

        if (student is null)
        {
            throw new InvalidOperationException("Student not found");
        }

        var driveFolder = new DriveFolder
        {
            UploadId = uploadId,
            DriveFolderId = driveFolderId,
            EnrolledSubjectId = assignment.SubjectOwnerId,
            Purpose = FolderPurpose.AssignmentSubmission,
            Name = student.StudentCardId,
            IsUsed = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.DriveFolders.Add(driveFolder);
        await _context.SaveChangesAsync();

        return driveFolder;
    }

    public async Task<AssignmentSubmission> CreateSubmissionAsync(AssignmentSubmission submission)
    {
        _context.AssignmentSubmissions.Add(submission);
        await _context.SaveChangesAsync();
        return submission;
    }

    public async Task<bool> UpdateSubmissionFolderAsync(long submissionId, string newFolderId)
    {
        var submission = await _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId)
            .FirstOrDefaultAsync();

        if (submission is null)
        {
            return false;
        }

        submission.FolderId = newFolderId;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteSubmissionFilesAsync(long submissionId, List<long> fileIds)
    {
        var submission = await _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId)
            .FirstOrDefaultAsync();

        if (submission is null)
        {
            return false;
        }

        var folder = await _context.DriveFolders
            .Where(x => x.DriveFolderId == submission.FolderId)
            .FirstOrDefaultAsync();

        if (folder is null)
        {
            return false;
        }

        var files = await _context.FileRecords
            .Where(x => x.DriveFolderId == folder.Id && fileIds.Contains(x.Id))
            .ToListAsync();

        foreach (var file in files)
        {
            _context.FileRecords.Remove(file);
        }

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<IReadOnlyList<FileRecord>> GetSubmissionFilesAsync(long submissionId)
    {
        var submission = await _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId)
            .FirstOrDefaultAsync();

        if (submission is null)
        {
            return Array.Empty<FileRecord>();
        }

        var folder = await _context.DriveFolders
            .Where(x => x.DriveFolderId == submission.FolderId)
            .FirstOrDefaultAsync();

        if (folder is null)
        {
            return Array.Empty<FileRecord>();
        }

        return await _context.FileRecords
            .Where(x => x.DriveFolderId == folder.Id)
            .OrderBy(x => x.Id)
            .ToListAsync();
    }

    public async Task<bool> UpdateSubmissionTimestampAsync(long submissionId)
    {
        var submission = await _context.AssignmentSubmissions
            .Where(x => x.Id == submissionId)
            .FirstOrDefaultAsync();

        if (submission is null)
        {
            return false;
        }

        submission.SubmittedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<string?> GetStudentCardIdAsync(long studentId)
    {
        return await _context.Students
            .Where(x => x.Id == studentId)
            .Select(x => x.StudentCardId)
            .FirstOrDefaultAsync();
    }

    public async Task<AssignmentAiGradingPreference?> GetByAssignmentIdAsync(long assignmentId) =>
        await _context.AssignmentAiGradingPreferences
            .Include(x => x.ModelAnswerFile)
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId);

    public async Task<AssignmentAiGradingPreference> CreateAsync(AssignmentAiGradingPreference preference)
    {
        _context.AssignmentAiGradingPreferences.Add(preference);
        
        await _context.SaveChangesAsync();
        await _context.FileRecords.Where(x => x.Id == preference.ModelAnswerFileId).ExecuteUpdateAsync
            (x => x.SetProperty(x=>x.Used,true));
        return preference;
    }

    public async Task<AssignmentAiGradingPreference?> UpdateAsync(AssignmentAiGradingPreference preference)
    {
        var existing = await _context.AssignmentAiGradingPreferences
            .FirstOrDefaultAsync(x => x.AssignmentId == preference.AssignmentId);

        if (existing is null)
        {
            return null;
        }

        existing.DoctorInstructions = preference.DoctorInstructions;
        existing.ModelAnswerFileId = preference.ModelAnswerFileId;

        await _context.SaveChangesAsync();
        await _context.FileRecords.Where(x => x.Id == preference.ModelAnswerFileId).ExecuteUpdateAsync
    (x => x.SetProperty(x => x.Used, true));
        return existing;
    }

    public async Task<bool> HasIncompleteJobAsync(long assignmentId) =>
        await _context.AssignmentAiGradingJobs
            .AnyAsync(x => x.AssignmentId == assignmentId &&
                           (x.Status == AiGradingJobStatus.Created || x.Status == AiGradingJobStatus.Pending));

    public async Task<AssignmentAiGradingJob> CreateJobAsync(long assignmentId)
    {
        var job = new AssignmentAiGradingJob
        {
            AssignmentId = assignmentId,
            Status = AiGradingJobStatus.Created,
            CreatedAtUtc = DateTime.UtcNow,
            SubmissionGradesCount = 0
        };

        _context.AssignmentAiGradingJobs.Add(job);
        await _context.SaveChangesAsync();
        return job;
    }

    public async Task<AssignmentAiGradingJob?> GetJobAsync(long jobId) =>
        await _context.AssignmentAiGradingJobs
            .FirstOrDefaultAsync(x => x.Id == jobId);

    public async Task<bool> UpdateJobAsync(AssignmentAiGradingJob job)
    {
        _context.AssignmentAiGradingJobs.Update(job);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteAsync(long assignmentId)
    {
        var preference = await _context.AssignmentAiGradingPreferences
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId);

        if (preference is null)
        {
            return false;
        }

        _context.AssignmentAiGradingPreferences.Remove(preference);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<AssignmentPdfDataDTO?> GetAssignmentPdfDataAsync(long assignmentId)
    {
        var assignment = await _context.Assignments
            .Where(x => x.Id == assignmentId &&
                        !x.IsDeleted &&
                        !x.EnrolledSubject!.Subject!.IsDeleted)
            .Select(x => new
            {
                x.Name,
                x.MaxGrade,
                x.SubjectOwnerId,
                SubjectName = x.EnrolledSubject!.Subject!.Name
            })
            .FirstOrDefaultAsync();

        if (assignment is null)
        {
            return null;
        }

        var rows = await (
            from enrollment in _context.StudentSubjectEnrollments
            join submission in _context.AssignmentSubmissions
                on new { AssignmentId = assignmentId, StudentId = enrollment.StudentId }
                equals new { submission.AssignmentId, submission.StudentId }
                into submissions
            from submission in submissions.DefaultIfEmpty()
            where enrollment.SubjectOwnerId == assignment.SubjectOwnerId && enrollment.IsAccepted
            orderby enrollment.Student!.User!.UserName, enrollment.StudentId
            select new StudentGradeRowDTO
            {
                StudentId = enrollment.StudentId,
                StudentName = enrollment.Student!.User!.UserName ?? string.Empty,
                Grade = submission == null ? null : submission.Grade,
                IsGraded = submission != null && submission.Grade != null
            })
            .ToListAsync();

        return new AssignmentPdfDataDTO
        {
            SubjectName = assignment.SubjectName,
            AssignmentName = assignment.Name,
            MaxGrade = assignment.MaxGrade,
            Rows = rows
        };
    }

    public async Task<SubjectPdfDataDTO?> GetSubjectPdfDataAsync(long enrolledSubjectId)
    {
        var subjectName = await _context.EnrolledSubjects
            .Where(x => x.Id == enrolledSubjectId && !x.Subject!.IsDeleted)
            .Select(x => x.Subject!.Name)
            .FirstOrDefaultAsync();

        if (subjectName is null)
        {
            return null;
        }

        var totalMax = await _context.Assignments
            .Where(a => a.SubjectOwnerId == enrolledSubjectId && !a.IsDeleted)
            .SumAsync(a => (decimal?)a.MaxGrade) ?? 0m;

        var students = await _context.StudentSubjectEnrollments
            .Where(e => e.SubjectOwnerId == enrolledSubjectId && e.IsAccepted)
            .Select(e => new
            {
                e.StudentId,
                StudentName = e.Student!.User!.UserName ?? string.Empty
            })
            .ToListAsync();

        var earnedByStudent = await _context.AssignmentSubmissions
            .Where(s => s.Assignment!.SubjectOwnerId == enrolledSubjectId &&
                        !s.Assignment.IsDeleted &&
                        s.Grade != null)
            .GroupBy(s => s.StudentId)
            .Select(g => new
            {
                StudentId = g.Key,
                Earned = g.Sum(s => s.Grade ?? 0m)
            })
            .ToDictionaryAsync(x => x.StudentId, x => x.Earned);

        var rows = students
            .OrderBy(s => s.StudentName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.StudentId)
            .Select(s => new StudentOverallGradeRowDTO
            {
                StudentId = s.StudentId,
                StudentName = s.StudentName,
                TotalEarned = earnedByStudent.TryGetValue(s.StudentId, out var earned) ? earned : 0m,
                TotalMax = totalMax,
                HasAnyGraded = earnedByStudent.ContainsKey(s.StudentId)
            })
            .ToList();

        return new SubjectPdfDataDTO
        {
            SubjectName = subjectName,
            Rows = rows
        };
    }

    private async Task<AssignmentResponseDTO> BuildResponseAsync(Assignment assignment)
    {
        string? driveFolderId = null;
        IReadOnlyList<AssignmentFileResponseDTO> files = Array.Empty<AssignmentFileResponseDTO>();

        if (assignment.DriveFolderId.HasValue)
        {
            driveFolderId = await _context.DriveFolders
                .Where(x => x.Id == assignment.DriveFolderId.Value)
                .Select(x => x.DriveFolderId)
                .FirstOrDefaultAsync();

            files = await GetFilesByFolderAsync(assignment.DriveFolderId.Value);
        }

        return new AssignmentResponseDTO
        {
            Id = assignment.Id,
            EnrolledSubjectId = assignment.SubjectOwnerId,
            Name = assignment.Name,
            Description = assignment.Description,
            SubmissionType = assignment.SubmissionType,
            MaxGrade = assignment.MaxGrade,
            DeadlineUtc = assignment.DeadlineUtc,
            DriveFolderId = driveFolderId,
            AddedDoctorId = assignment.AddedDoctorId,
            AddedLeaderId = assignment.AddedLeaderId,
            CreatedAtUtc = assignment.CreatedAtUtc,
            Files = files.ToList()
        };
    }

    public async Task<AssignmentAiGradingJob?> GetPendingJobAsync(long assignmentId) =>
        await _context.AssignmentAiGradingJobs
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId && x.Status == AiGradingJobStatus.Created);

    public async Task<IReadOnlyList<UngradedSubmissionDTO>> GetUngradedSubmissionsAsync(long assignmentId)
    {
        var assignment = await _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted)
            .Select(x => new { x.SubjectOwnerId, x.MaxGrade })
            .FirstOrDefaultAsync();

        if (assignment is null)
        {
            return Array.Empty<UngradedSubmissionDTO>();
        }

        return await (
            from enrollment in _context.StudentSubjectEnrollments
            join submission in _context.AssignmentSubmissions
                on new { AssignmentId = assignmentId, StudentId = enrollment.StudentId }
                equals new { submission.AssignmentId, submission.StudentId }
                into submissions
            from submission in submissions.DefaultIfEmpty()
            where enrollment.SubjectOwnerId == assignment.SubjectOwnerId
                  && enrollment.IsAccepted
                  && submission != null
                  && submission.Grade == null
            orderby enrollment.Student!.User!.UserName, enrollment.StudentId
            select new UngradedSubmissionDTO
            {
                SubmissionId = submission.Id,
                StudentId = enrollment.StudentId,
                StudentName = enrollment.Student!.User!.UserName ?? string.Empty,
                FolderId = submission.FolderId
            })
            .ToListAsync();
    }

    public Task<AssignmentSubmission?> GetSubmissionAsync(long submissionId) =>
        _context.AssignmentSubmissions
            .FirstOrDefaultAsync(x => x.Id == submissionId);

    public async Task<Assignment?> GetAssignmentWithDetailsAsync(long assignmentId) =>
        await _context.Assignments
            .Where(x => x.Id == assignmentId && !x.IsDeleted)
            .Include(x => x.EnrolledSubject)
                .ThenInclude(es => es.Subject)
            .Include(x => x.Submissions)
            .FirstOrDefaultAsync();

    public async Task<AssignmentAiGradingPreference?> GetAiGradingPreferenceWithModelAnswerAsync(long assignmentId) =>
        await _context.AssignmentAiGradingPreferences
            .Include(x => x.ModelAnswerFile).Include(x=>x.Assignment)
        .Select(x => new AssignmentAiGradingPreference
        {
            AssignmentId = assignmentId,
            Id = x.Id,
            DoctorInstructions = x.DoctorInstructions,
            ModelAnswerFileId = x.ModelAnswerFileId,
            Assignment = x.Assignment,
            ModelAnswerFile = x.ModelAnswerFile
        })
            .FirstOrDefaultAsync(x => x.AssignmentId == assignmentId);

    public async Task<bool> HasOtherIncompleteJobAsync(long assignmentId, long excludeJobId) =>
        await _context.AssignmentAiGradingJobs
            .AnyAsync(x => x.AssignmentId == assignmentId
                && x.Id != excludeJobId
                && (x.Status == AiGradingJobStatus.Created || x.Status == AiGradingJobStatus.Pending));
}
