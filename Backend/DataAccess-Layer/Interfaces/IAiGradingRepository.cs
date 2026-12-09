using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;

namespace DataAccess_Layer.Interfaces;

public interface IAiGradingRepository
{
    Task<AiGradingSession?> GetActiveSessionAsync(Guid requestId);
    Task<(bool Created, AiGradingSession? Session)> TryCreateSessionAsync(AiGradingSession session);
    Task<int> StopExpiredSessionsAsync(long assignmentId, DateTime thresholdUtc, DateTime nowUtc);
    Task<bool> TryStartSessionAsync(long sessionId, DateTime startedAtUtc);
    Task<bool> IncrementGradedCountAsync(long sessionId);
    Task<bool> CompleteSessionAsync(long sessionId, DateTime completedAtUtc);
    Task<bool> StopSessionAsync(long sessionId, DateTime completedAtUtc, string? errorMessage);
    Task<AiGradingSession?> CompleteAndCreateNextSessionAsync(long completedSessionId, AiGradingSession next, DateTime completedAtUtc);
    Task<IReadOnlyList<AiSubmissionTargetDTO>> GetUngradedTargetsAsync(long assignmentId, int take);
    Task<int> CountRemainingUngradedAsync(long assignmentId);
    Task<string?> GetDoctorEmailAsync(long doctorId);
    Task<AiGradingPdfDataDTO?> GetAiGradingPdfDataAsync(Guid requestId);
}
