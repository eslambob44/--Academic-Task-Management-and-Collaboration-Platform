using System.Text.Json;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Extensions.Logging;

namespace Business_Layer.Services;

public sealed class clsGradingAiGradingJob
{
    private const int BatchSize = 50;
    private const int MaxExecutionHours = 1;

    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDoctorRepository _doctorRepository;
    private readonly IFileService _fileService;
    private readonly IAssignmentService _assignmentService;
    private readonly IPdfGenerationService _pdfService;
    private readonly IEmailSender _emailService;
    private readonly IEnumerable<IAiService> _aiServices;
    private readonly ILogger<clsGradingAiGradingJob> _logger;

    public clsGradingAiGradingJob(
        IAssignmentRepository assignmentRepository,
        IDoctorRepository doctorRepository,
        IFileService fileService,
        IAssignmentService assignmentService,
        IPdfGenerationService pdfService,
        IEmailSender emailService,
        IEnumerable<IAiService> aiServices,
        ILogger<clsGradingAiGradingJob> logger)
    {
        _assignmentRepository = assignmentRepository;
        _doctorRepository = doctorRepository;
        _fileService = fileService;
        _assignmentService = assignmentService;
        _pdfService = pdfService;
        _emailService = emailService;
        _aiServices = aiServices.ToList();
        _logger = logger;
    }

    public async Task ExecuteAsync(long assignmentId, long doctorId, CancellationToken hangfireToken = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(hangfireToken);
        timeoutCts.CancelAfter(TimeSpan.FromHours(MaxExecutionHours));

        var cancellationToken = timeoutCts.Token;

        try
        {
            // Step 1: Authorization check
            var assignment = await _assignmentRepository.GetAssignmentWithDetailsAsync(assignmentId);
            if (assignment is null)
            {
                await SendFailureEmailAsync(doctorId, assignmentId, "Assignment not found");
                return;
            }

            var allowed = await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId);
            if (!allowed)
            {
                _logger.LogWarning("Doctor {DoctorId} not authorized for assignment {AssignmentId}", doctorId, assignmentId);
                await SendFailureEmailAsync(doctorId, assignmentId, "Not authorized to grade this assignment");
                return;
            }

            // Step 2: Find grading job
            var job = await _assignmentRepository.GetPendingJobAsync(assignmentId);
            if (job is null)
            {
                _logger.LogWarning("No pending AI grading job found for assignment {AssignmentId}", assignmentId);
                await SendFailureEmailAsync(doctorId, assignmentId, "No grading job found");
                return;
            }

            // Check for other incomplete jobs (Created or Pending)
            var hasIncomplete = await _assignmentRepository.HasIncompleteJobAsync(assignmentId);
            if (hasIncomplete)
            {
                // There might be another job in Created or Pending status
                // We already have the Created job, but check if there's a Pending one too
                // Since we're claiming this one, and HasIncompleteJobAsync includes Created,
                // this check might be redundant. But per spec: "If another job has status Created or Pending (incomplete): mark Failed"
                // We are the Created job, so we should only fail if there's a DIFFERENT job in Created or Pending
                var otherJobs = await _assignmentRepository.HasOtherIncompleteJobAsync(assignmentId, job.Id);
                if (otherJobs)
                {
                    _logger.LogWarning("Another incomplete job exists for assignment {AssignmentId}", assignmentId);
                    await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "Another grading job is already in progress");
                    return;
                }
            }

            // Claim the job
            var claimed = await _assignmentService.ClaimJobAsync(job.Id);
            if (!claimed)
            {
                _logger.LogWarning("Failed to claim job {JobId}", job.Id);
                await SendFailureEmailAsync(doctorId, assignmentId, "Could not claim grading job");
                return;
            }

            job.Status = AiGradingJobStatus.Pending;

            // Step 3: Load grading context (once)
            var aiPreference = await _assignmentRepository.GetAiGradingPreferenceWithModelAnswerAsync(assignmentId);
            if (aiPreference is null)
            {
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "No AI grading preferences configured");
                return;
            }

            // Download model answer file if specified
            Stream? modelAnswerStream = null;
            string? modelAnswerFileName = null;
            string? modelAnswerMimeType = null;
            if (aiPreference.ModelAnswerFileId.HasValue)
            {
                var downloadResult = await _fileService.DownloadFileByIdAsync(
                    aiPreference.ModelAnswerFileId.Value,
                    cancellationToken);

                if (downloadResult.Result.Succeeded && downloadResult.File != null)
                {
                    modelAnswerStream = new MemoryStream(downloadResult.File.Content);
                    modelAnswerFileName = downloadResult.File.FileName;
                    modelAnswerMimeType = downloadResult.File.MimeType;
                }
            }

            // Build first message for AI sessions
            var firstMessage = BuildFirstMessage(assignment, aiPreference, modelAnswerFileName);

            // Step 4: Build ungraded queue
            var ungradedQueue = await _assignmentRepository.GetUngradedSubmissionsAsync(assignmentId);
            var queue = new Queue<UngradedSubmissionDTO>(ungradedQueue);
            var totalInQueue = queue.Count;

            if (totalInQueue == 0)
            {
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "No ungraded submissions found");
                return;
            }

            // Step 5: Batch processing loop
            var availableServices = _aiServices.ToList();
            var gradedInThisRun = new List<GradedSubmissionRecord>();
            var completedSuccessfully = false;

            while (queue.Count > 0 && availableServices.Count > 0 && !cancellationToken.IsCancellationRequested)
            {
                var batch = new List<UngradedSubmissionDTO>();
                for (int i = 0; i < BatchSize && queue.Count > 0; i++)
                {
                    batch.Add(queue.Dequeue());
                }

                var batchSuccess = await ProcessBatchAsync(
                    batch,
                    availableServices,
                    firstMessage,
                    modelAnswerStream,
                    modelAnswerFileName,
                    modelAnswerMimeType,
                    assignment,
                    doctorId,
                    gradedInThisRun,
                    job,
                    cancellationToken);

                if (!batchSuccess && availableServices.Count > 0)
                {
                    // Service failed mid-batch - remove it and put remaining back to front of queue
                    var failedService = availableServices[0];
                    availableServices.RemoveAt(0);
                    _logger.LogWarning("AI service removed from available list. Remaining: {Count}", availableServices.Count);

                    // Remaining items in batch that weren't processed go back to front
                    foreach (var item in batch.Where(b => !gradedInThisRun.Any(g => g.StudentId == b.StudentId)))
                    {
                        var tempQueue = new Queue<UngradedSubmissionDTO>();
                        tempQueue.Enqueue(item);
                        while (queue.Count > 0)
                        {
                            tempQueue.Enqueue(queue.Dequeue());
                        }
                        queue = tempQueue;
                    }
                }
                else if (batchSuccess)
                {
                    // Batch fully processed
                    if (queue.Count == 0)
                    {
                        completedSuccessfully = true;
                        break;
                    }
                }
            }

            // Step 9: Finalize job status
            if (cancellationToken.IsCancellationRequested)
            {
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "Job timed out after 1 hour");
                return;
            }

            if (queue.Count == 0)
            {
                // All done
                await _assignmentService.CompleteJobAsync(job.Id, gradedInThisRun.Count);
                completedSuccessfully = true;
            }
            else if (availableServices.Count == 0)
            {
                // All AI services failed
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "All AI services failed");
                return;
            }
            else if (gradedInThisRun.Count == 0)
            {
                // Zero submissions graded
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "No submissions could be graded");
                return;
            }
            else
            {
                // Partial completion
                await FailAndEmailAsync(doctorId, job.Id, assignment.Name, "Job incomplete");
                return;
            }

            // Step 10: Generate PDF & Email Doctor
            if (gradedInThisRun.Count > 0)
            {
                var pdfBytes = _pdfService.GenerateAiGradingReportPdf(
                    assignment.Name,
                    aiPreference.DoctorInstructions ?? string.Empty,
                    gradedInThisRun);

                var subject = completedSuccessfully
                    ? $"AI Grading Complete: {assignment.Name}"
                    : $"AI Grading Partial: {assignment.Name}";

                var subjectName = assignment.EnrolledSubject?.Subject?.Name ?? "Unknown Subject";
                var body = completedSuccessfully
                    ? $"AI grading for assignment '{assignment.Name}' (Subject: {subjectName}) has completed successfully. {gradedInThisRun.Count} submissions were graded. The detailed grading report is attached."
                    : $"AI grading for assignment '{assignment.Name}' (Subject: {subjectName}) did not complete for all submissions. {gradedInThisRun.Count} submissions were graded. The partial grading report is attached.";

                var doctorEmail = await GetDoctorEmailAsync(doctorId);
                if (!string.IsNullOrEmpty(doctorEmail))
                {
                    await _emailService.SendAsync(
                        doctorEmail,
                        subject,
                        body,
                        pdfBytes,
                        $"AI-Grading-Report-{assignment.Name.Replace(" ", "-")}.pdf",
                        "application/pdf",
                        cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("AI Grading Job timed out for assignment {AssignmentId}", assignmentId);
            // Job already marked as failed in the loop
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in AI Grading Job for assignment {AssignmentId}", assignmentId);
            // Don't throw - graceful return
        }
    }

    private string BuildFirstMessage(Assignment assignment, AssignmentAiGradingPreference preference, string? modelAnswerFileName)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("You are an AI grader for an academic assignment.");
        sb.AppendLine();
        sb.AppendLine($"Assignment Name: {assignment.Name}");
        if (!string.IsNullOrEmpty(assignment.Description))
        {
            sb.AppendLine($"Assignment Description: {assignment.Description}");
        }
        sb.AppendLine($"Max Grade: {assignment.MaxGrade}");
        sb.AppendLine();
        sb.AppendLine("Doctor Instructions:");
        sb.AppendLine(preference.DoctorInstructions ?? "(No specific instructions provided)");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(modelAnswerFileName))
        {
            sb.AppendLine($"Model Answer File: {modelAnswerFileName} (attached)");
        }
        sb.AppendLine();
        sb.AppendLine("Grading Prompt:");
        sb.AppendLine("For each student submission, provide a grade (0 to max grade) and constructive feedback.");
        sb.AppendLine("Respond with JSON in this exact format: {\"grade\": <number>, \"feedback\": \"<string>\"}");
        sb.AppendLine("Grade must be a number with at most 2 decimal places. Feedback must be a string.");
        return sb.ToString();
    }

    private async Task<bool> ProcessBatchAsync(
        List<UngradedSubmissionDTO> batch,
        List<IAiService> availableServices,
        string firstMessage,
        Stream? modelAnswerStream,
        string? modelAnswerFileName,
        string? modelAnswerMimeType,
        Assignment assignment,
        long doctorId,
        List<GradedSubmissionRecord> gradedInThisRun,
        AssignmentAiGradingJob job,
        CancellationToken cancellationToken)
    {
        if (availableServices.Count == 0)
        {
            return false;
        }

        var aiService = availableServices[0];

        try
        {
            // Start AI session
            var sessionId = await aiService.StartSessionAsync("flash", firstMessage, cancellationToken);

            // Send model answer file if available
            if (modelAnswerStream != null && modelAnswerFileName != null && modelAnswerMimeType != null)
            {
                modelAnswerStream.Position = 0;
                await aiService.SendMessageUntilSuccessAsync(
                    sessionId,
                    "Here is the model answer file:",
                    new[] { (modelAnswerStream, modelAnswerMimeType, modelAnswerFileName) },
                    cancellationToken);
            }

            // Process each submission in batch
            foreach (var submissionDto in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Download submission files
                var files = new List<(Stream Content, string MimeType, string FileName)>();
                var submissionFiles = await _assignmentRepository.GetSubmissionFilesAsync(submissionDto.SubmissionId);
                foreach (var fileRecord in submissionFiles)
                {
                    var fileDownload = await _fileService.DownloadSubmissionFileAsync(
                        submissionDto.SubmissionId,
                        fileRecord.Id,
                        doctorId,
                        true,
                        cancellationToken);

                    if (fileDownload.Result.Succeeded && fileDownload.File != null)
                    {
                        files.Add((new MemoryStream(fileDownload.File.Content), fileDownload.File.MimeType, fileDownload.File.FileName));
                    }
                }

                // Build message for this student
                var studentMessage = $"Student Name: {submissionDto.StudentName}\n\nSubmission Files Attached.";

                // Send to AI
                var response = await aiService.SendMessageUntilSuccessAsync(
                    sessionId,
                    studentMessage,
                    files.Count > 0 ? files : null,
                    cancellationToken);

                // Parse response
                var (grade, feedback) = ParseAiResponse(response, assignment.MaxGrade);
                if (!grade.HasValue)
                {
                    _logger.LogWarning("Failed to parse AI response for submission {SubmissionId}: {Response}", submissionDto.SubmissionId, response);
                    // Put back to queue and continue
                    return false;
                }

                // Idempotency check: re-query submission
                var submission = await _assignmentRepository.GetSubmissionAsync(submissionDto.SubmissionId);
                if (submission is null || submission.Grade != null)
                {
                    _logger.LogInformation("Submission {SubmissionId} already graded, skipping", submissionDto.SubmissionId);
                    continue;
                }

                // Call GradeSubmissionAsync (saves grade, emails student)
                var gradeResult = await _assignmentService.GradeSubmissionAsync(
                    assignment.Id,
                    submissionDto.SubmissionId,
                    doctorId,
                    new GradeSubmissionRequest
                    {
                        Grade = grade.Value,
                        Feedback = feedback
                    },
                    cancellationToken);

                if (!gradeResult.Result.Succeeded)
                {
                    _logger.LogError("Failed to save grade for submission {SubmissionId}: {Error}", submissionDto.SubmissionId, gradeResult.Result.Description);
                    return false;
                }

                // Add to graded list for PDF
                gradedInThisRun.Add(new GradedSubmissionRecord
                {
                    StudentName = submissionDto.StudentName,
                    StudentId = submissionDto.StudentId,
                    Grade = grade.Value,
                    Feedback = feedback,
                    GradedAtUtc = DateTime.UtcNow
                });

                // Increment job counter
                job.SubmissionGradesCount = gradedInThisRun.Count;
                await _assignmentRepository.UpdateJobAsync(job);
            }

            // End AI session
            await aiService.EndSessionAsync(sessionId, cancellationToken);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI service failed during batch processing");
            return false;
        }
    }

    private (decimal? grade, string feedback) ParseAiResponse(string response, decimal maxGrade)
    {
        try
        {
            // Try to extract JSON from response
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');
            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                var json = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
                var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("grade", out var gradeElement) &&
                    root.TryGetProperty("feedback", out var feedbackElement))
                {
                    var grade = gradeElement.GetDecimal();
                    var feedback = feedbackElement.GetString() ?? string.Empty;

                    // Clamp grade to valid range
                    if (grade < 0) grade = 0;
                    if (grade > maxGrade) grade = maxGrade;

                    // Round to 2 decimal places
                    grade = Math.Round(grade, 2);

                    return (grade, feedback);
                }
            }
        }
        catch (Exception)
        {
            // Fall through to null
        }

        return (null, string.Empty);
    }

    private async Task FailAndEmailAsync(long doctorId, long jobId, string assignmentName, string errorMessage)
    {
        await _assignmentService.FailJobAsync(jobId, errorMessage);
        await SendFailureEmailAsync(doctorId, jobId, errorMessage);
    }

    private async Task SendFailureEmailAsync(long doctorId, long jobId, string errorMessage)
    {
        var doctorEmail = await GetDoctorEmailAsync(doctorId);
        if (!string.IsNullOrEmpty(doctorEmail))
        {
            await _emailService.SendAsync(
                doctorEmail,
                $"AI Grading Failed: Assignment ID {jobId}",
                $"AI grading could not be completed. No submissions were graded.",
                CancellationToken.None);
        }
    }

    private async Task<string?> GetDoctorEmailAsync(long doctorId)
    {
        // Fetch doctor's email from IdentityUser via the Doctor entity
        var doctor = await _doctorRepository.GetEntityByIdAsync(doctorId);
        
        return doctor?.User?.Email;
    }
}