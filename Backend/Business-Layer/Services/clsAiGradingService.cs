using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Options;
using Business_Layer.Utilities;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace Business_Layer.Services;

public class clsAiGradingService : IAiGradingService
{
    private readonly IAssignmentRepository _assignmentRepository;
    private readonly IDriveService _driveService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAiGradingRepository _aiGradingRepository;
    private readonly IFileService _fileService;
    private readonly clsAiGradingSettings _settings;
    private readonly clsTimeProvider _timeProvider;

    public clsAiGradingService(
        IAssignmentRepository assignmentRepository,
        IDriveService driveService,
        IBackgroundJobClient backgroundJobClient,
        IAiGradingRepository aiGradingRepository,
        IFileService fileService,
        IOptions<clsAiGradingSettings> settings,
        clsTimeProvider timeProvider)
    {
        _assignmentRepository = assignmentRepository;
        _driveService = driveService;
        _backgroundJobClient = backgroundJobClient;
        _aiGradingRepository = aiGradingRepository;
        _fileService = fileService;
        _settings = settings.Value;
        _timeProvider = timeProvider;
    }

    public async Task<(OperationResult Result, string? Message)> RequestGradingAsync(
        long assignmentId,
        long doctorProfileId,
        string? instructions,
        DriveUploadFile? answerFile,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorProfileId <= 0)
            return (OperationResult.Failed("InvalidRequest", "A valid assignment and user profile are required."), null);

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);
        if (assignment.IsDeleted)
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);

        // Check if enrolled subject is active (not deleted)
        if (!await _assignmentRepository.IsEnrolledSubjectActiveAsync(assignment.SubjectOwnerId))
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);

        var allowed = await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorProfileId);
        if (!allowed)
            return (OperationResult.Failed("NotAllowed", "You are not allowed to grade this assignment."), null);

        var instructionsTrimmed = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
        int instructionLen = instructionsTrimmed?.Length ?? 0;
        if (instructionLen > _settings.InstructionsMaxLength)
            return (OperationResult.Failed("InvalidRequest", $"The instructions must be at most {_settings.InstructionsMaxLength} characters."), null);

        int ungradedCount = await _assignmentRepository.CountUngradedSubmissionsAsync(assignmentId);
        if (ungradedCount == 0)
            return (OperationResult.Failed("NothingToGrade", "There are no ungraded submissions for this assignment."), null);

        var nowUtc = _timeProvider.GetUtcNow();
        await _aiGradingRepository.StopExpiredSessionsAsync(assignmentId, nowUtc.AddMinutes(-_settings.StaleGraceMinutes), nowUtc);

        var newSession = new AiGradingSession
        {
            RequestId = Guid.NewGuid(),
            AssignmentId = assignmentId,
            DoctorId = doctorProfileId,
            Instructions = instructionsTrimmed,
            Status = AiGradingSessionStatus.Pending,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = nowUtc.AddMinutes(_settings.DeadlineMinutes),
            TotalSubmissions = ungradedCount,
            GradedCount = 0
        };

        var (created, session) = await _aiGradingRepository.TryCreateSessionAsync(newSession);
        if (!created)
            return (OperationResult.Failed("AiGradingInProgress", "An AI grading session is already in progress for this assignment."), null);

        try
        {
            var instructionsResult = await _assignmentRepository.SetAiInstructionsAsync(assignmentId, instructionsTrimmed);
            if (!instructionsResult)
            {
                await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), "UploadFailed");
                return (OperationResult.Failed("UploadFailed", "Failed to save instructions."), null);
            }

            if (answerFile is not null)
            {
                var existingFile = await _assignmentRepository.GetAiAnswerFileAsync(assignmentId);
                if (existingFile is not null)
                {
                    var storedDownload = await _driveService.DownloadAsync(existingFile.DriveFileId, cancellationToken);
                    if (storedDownload is not null && storedDownload.Content is not null)
                    {
                        var storedHash = Convert.ToBase64String(SHA256.HashData(storedDownload.Content));
                        var newHashBytes = new byte[answerFile.Content.Length];
                        answerFile.Content.Position = 0;
                        await answerFile.Content.ReadExactlyAsync(newHashBytes, cancellationToken);
                        var newHash = Convert.ToBase64String(SHA256.HashData(newHashBytes));

                        // Rewind stream for the save branch
                        answerFile.Content.Position = 0;

                        if (storedHash != newHash)
                        {
                            var deleteResult = await _fileService.DeleteAiAnswerFileAsync(assignmentId, doctorProfileId, cancellationToken);
                            if (!deleteResult.Succeeded)
                            {
                                await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), deleteResult.ErrorCode);
                                return (OperationResult.Failed(deleteResult.ErrorCode ?? "UploadFailed", deleteResult.Description ?? "Failed to delete existing answer key."), null);
                            }
                            
                            var saveResult = await _fileService.SaveAiAnswerFileAsync(assignmentId, doctorProfileId, answerFile, cancellationToken);
                            if (!saveResult.Result.Succeeded)
                            {
                                await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), saveResult.Result.ErrorCode);
                                return (OperationResult.Failed(saveResult.Result.ErrorCode ?? "UploadFailed", saveResult.Result.Description ?? "Failed to save answer key."), null);
                            }
                        }
                    }
                    else
                    {
                        await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), "UploadFailed");
                        return (OperationResult.Failed("UploadFailed", "Failed to download existing answer key for comparison."), null);
                    }
                }
                else
                {
                    // Ensure stream is at position 0 for upload
                    answerFile.Content.Position = 0;
                    var saveResult = await _fileService.SaveAiAnswerFileAsync(assignmentId, doctorProfileId, answerFile, cancellationToken);
                    if (!saveResult.Result.Succeeded)
                    {
                        await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), saveResult.Result.ErrorCode);
                        return (OperationResult.Failed(saveResult.Result.ErrorCode ?? "UploadFailed", saveResult.Result.Description ?? "Failed to save answer key."), null);
                    }
                }
            }

            try
            {
                _backgroundJobClient.Enqueue<IAiGradingJob>(job => job.RunAsync(newSession.RequestId));
            }
            catch
            {
                await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), "GradingStartFailed");
                return (OperationResult.Failed("GradingStartFailed", "Failed to start the grading job."), null);
            }

            return (OperationResult.Success(), "When grading finish , we will send you an email");
        }
        catch (Exception ex)
        {
            await _aiGradingRepository.StopSessionAsync(newSession.Id, _timeProvider.GetUtcNow(), ex.Message);
            return (OperationResult.Failed("UploadFailed", ex.Message), null);
        }
    }

    public async Task<(OperationResult Result, AiGradingDraftDTO? Draft)> GetDraftAsync(
        long assignmentId,
        long doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || doctorProfileId <= 0)
            return (OperationResult.Failed("InvalidRequest", "A valid assignment and user profile are required."), null);

        var assignment = await _assignmentRepository.GetByIdAsync(assignmentId);
        if (assignment is null)
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);

        var allowed = await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorProfileId);
        if (!allowed)
            return (OperationResult.Failed("NotAllowed", "You are not allowed to view this draft."), null);

        var draft = await _assignmentRepository.GetAiGradingDraftAsync(assignmentId);
        if (draft is null)
            return (OperationResult.Failed("AssignmentNotFound", "The assignment could not be found."), null);

        if (draft.AnswerFile is not null)
        {
            var fileRecord = await _assignmentRepository.GetAiAnswerFileAsync(assignmentId);
            if (fileRecord is not null)
            {
                try
                {
                    var download = await _driveService.DownloadAsync(fileRecord.DriveFileId, cancellationToken);
                    if (download is null || download.Content is null)
                    {
                        return (OperationResult.Failed("DownloadFailed", "Failed to download the answer file."), null);
                    }

                    draft.AnswerFile.ContentBase64 = Convert.ToBase64String(download.Content);
                }
                catch
                {
                    return (OperationResult.Failed("DownloadFailed", "Failed to download the answer file."), null);
                }
            }
        }

        return (OperationResult.Success(), draft);
    }
}