using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Options;

namespace Business_Layer.Services;

public class clsAiGradingJob : IAiGradingJob
{
    private readonly IAiGradingRepository _aiGradingRepository;
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveService _driveService;
    private readonly IAssignmentGrader _grader;
    private readonly IAssignmentNotificationService _notificationService;
    private readonly IEmailSender _emailSender;
    private readonly IPdfGenerationService _pdfService;
    private readonly clsAiGradingSettings _settings;
    private readonly clsTimeProvider _timeProvider;

    public clsAiGradingJob(
        IAiGradingRepository aiGradingRepository,
        IAssignmentRepository assignmentRepository,
        IDriveService driveService,
        IAssignmentGrader grader,
        IAssignmentNotificationService notificationService,
        IEmailSender emailSender,
        IPdfGenerationService pdfService,
        IOptions<clsAiGradingSettings> options,
        clsTimeProvider timeProvider)
    {
        _aiGradingRepository = aiGradingRepository;
        _assignmentRepository = assignmentRepository;
        _driveService = driveService;
        _grader = grader;
        _notificationService = notificationService;
        _emailSender = emailSender;
        _pdfService = pdfService;
        _settings = options.Value;
        _timeProvider = timeProvider;
    }

    public async Task RunAsync(Guid requestId)
    {
        var session = await _aiGradingRepository.GetActiveSessionAsync(requestId);
        if (session is null) return;

        long assignmentId = session.AssignmentId;
        long doctorId = session.DoctorId;

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
        {
            await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "Assignment not found");
            return;
        }

        var subjectName = await _assignmentRepository.GetSubjectNameAsync(assignment.SubjectOwnerId);
        if (subjectName is null)
        {
            await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "Subject not found");
            return;
        }

        // Download answer key once per run
        GraderFile? answerFile = null;
        var answerFileRecord = await _assignmentRepository.GetAiAnswerFileAsync(assignmentId);
        if (answerFileRecord != null)
        {
            var download = await _driveService.DownloadAsync(answerFileRecord.DriveFileId);
            if (download?.Content != null)
            {
                answerFile = new GraderFile
                {
                    FileName = answerFileRecord.FileName,
                    MimeType = answerFileRecord.MimeType,
                    Content = download.Content
                };
            }
        }

        var initialTotal = session.TotalSubmissions;
        string? stopReason = null; // "deadline" | "no-progress" | "handoff-failed"

        while (true)
        {
            if (_timeProvider.GetUtcNow() >= session.ExpiresAtUtc)
            {
                await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "Deadline exceeded");
                stopReason = "deadline";
                break;
            }

            var started = await _aiGradingRepository.TryStartSessionAsync(session.Id, _timeProvider.GetUtcNow());
            if (!started)
            {
                var refreshed = await _aiGradingRepository.GetActiveSessionAsync(requestId);
                if (refreshed is null || refreshed.Status != AiGradingSessionStatus.Running)
                    return;
            }

            var targets = await _aiGradingRepository.GetUngradedTargetsAsync(assignmentId, _settings.SessionMaxGrades);
            if (targets.Count == 0)
            {
                await _aiGradingRepository.CompleteSessionAsync(session.Id, _timeProvider.GetUtcNow());
                break;
            }

            var batchHadTargets = targets.Count > 0;
            var batchSuccessfulGrades = 0;
            var deadlineHit = false;
            var quotaHit = false;

            foreach (var target in targets)
            {
                if (_timeProvider.GetUtcNow() >= session.ExpiresAtUtc)
                {
                    await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "Deadline exceeded");
                    stopReason = "deadline";
                    deadlineHit = true;
                    break;
                }

                var submissionFiles = await _assignmentRepository.GetSubmissionFilesAsync(target.SubmissionId);
                if (submissionFiles.Count == 0) continue;

                var files = new List<GraderFile>();
                foreach (var sf in submissionFiles)
                {
                    var download = await _driveService.DownloadAsync(sf.DriveFileId);
                    if (download?.Content != null)
                    {
                        files.Add(new GraderFile
                        {
                            FileName = sf.FileName,
                            MimeType = sf.MimeType,
                            Content = download.Content
                        });
                    }
                }

                if (files.Count == 0) continue;

                var graderRequest = new GraderGradeRequest
                {
                    AssignmentName = assignment.Name,
                    AssignmentDescription = assignment.Description,
                    MaxGrade = assignment.MaxGrade,
                    Instructions = session.Instructions,
                    AnswerFile = answerFile,
                    Files = files,
                    StudentName = target.StudentName
                };

                try
                {
                    var timeout = TimeSpan.FromSeconds(Math.Min(_settings.PerSubmissionTimeoutSeconds,
                        (session.ExpiresAtUtc - _timeProvider.GetUtcNow()).TotalSeconds));
                    using var cts = new CancellationTokenSource(timeout);
                    var gradeResult = await _grader.GradeAsync(graderRequest, cts.Token);

                    if (gradeResult.Grade < 0 || gradeResult.Grade > assignment.MaxGrade ||
                        decimal.Round(gradeResult.Grade, 2) != gradeResult.Grade)
                    {
                        continue;
                    }

                    var feedback = gradeResult.Feedback?.Trim();
                    if (feedback is not null && feedback.Length > _settings.MaxFeedbackLength)
                        feedback = feedback[.._settings.MaxFeedbackLength];

                    var graded = await _assignmentRepository.AssignAiGradeAsync(
                        target.SubmissionId, assignmentId, requestId, gradeResult.Grade, feedback,
                        doctorId, _timeProvider.GetUtcNow());

                    if (graded)
                    {
                        await _aiGradingRepository.IncrementGradedCountAsync(session.Id);
                        await _notificationService.SendSubmissionGradedEmailAsync(target.SubmissionId, CancellationToken.None);
                        batchSuccessfulGrades++;
                    }
                }
                catch (clsAiQuotaExceededException)
                {
                    await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "AI provider daily quota reached");
                    quotaHit = true;
                    break;
                }
                catch (Exception)
                {
                    continue;
                }
            }

            if (deadlineHit)
                break; // exactly one stop per session

            if (quotaHit)
            {
                stopReason = "quota";
                break;
            }

            // Infinite-churn guard: if batch had targets but zero successful grades, stop
            if (batchHadTargets && batchSuccessfulGrades == 0)
            {
                await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "No successful grades in batch, stopping to avoid infinite loop");
                stopReason = "no-progress";
                break;
            }

            var remaining = await _aiGradingRepository.CountRemainingUngradedAsync(assignmentId);
            if (remaining == 0)
            {
                await _aiGradingRepository.CompleteSessionAsync(session.Id, _timeProvider.GetUtcNow());
                break;
            }

            var nextSession = new AiGradingSession
            {
                RequestId = requestId,
                AssignmentId = assignmentId,
                DoctorId = doctorId,
                Instructions = session.Instructions,
                Status = AiGradingSessionStatus.Pending,
                CreatedAtUtc = _timeProvider.GetUtcNow(),
                ExpiresAtUtc = session.ExpiresAtUtc,
                TotalSubmissions = remaining,
                GradedCount = 0
            };

            var next = await _aiGradingRepository.CompleteAndCreateNextSessionAsync(session.Id, nextSession, _timeProvider.GetUtcNow());
            if (next is null)
            {
                await _aiGradingRepository.StopSessionAsync(session.Id, _timeProvider.GetUtcNow(), "Failed to create next session");
                stopReason = "handoff-failed";
                break;
            }

            session = next;
        }

        // Send report email exactly once
        var pdfData = await _aiGradingRepository.GetAiGradingPdfDataAsync(requestId);
        if (pdfData is null)
            return;

        var gradedCount = pdfData.Rows.Count; // source of truth

        var pdf = _pdfService.GenerateAiGradingPdf(pdfData);
        var doctorEmail = await _aiGradingRepository.GetDoctorEmailAsync(doctorId);
        if (!string.IsNullOrEmpty(doctorEmail))
        {
            var subject = $"AI grading finished: {assignment.Name} - {subjectName}";
            
            var body = $"<p>AI grading has finished for assignment <strong>{assignment.Name}</strong> in subject <strong>{subjectName}</strong>.</p>" +
                $"<p>Total submissions: {initialTotal}. Graded: {gradedCount}.</p>";

            string statusMessage = stopReason switch
            {
                "deadline" => "The process was stopped by the 1-hour deadline.",
                "no-progress" => "The process was stopped before completing all submissions.",
                "handoff-failed" => "The process was stopped before completing all submissions.",
                "quota" => "The process was stopped because the AI provider's daily quota was reached.",
                _ => "The process completed successfully."
            };
            body += $"<p>{statusMessage}</p>";

            // Sanitize filename
            var fileName = SanitizeFileName($"{assignment.Name}-{subjectName}") + ".pdf";

            await _emailSender.SendWithAttachmentAsync(
                doctorEmail,
                subject,
                body,
                fileName,
                pdf);
        }
    }

    private static string SanitizeFileName(string value)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? "report" : value.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new System.Text.StringBuilder(trimmed.Length);

        foreach (var character in trimmed)
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        return builder.ToString();
    }
}