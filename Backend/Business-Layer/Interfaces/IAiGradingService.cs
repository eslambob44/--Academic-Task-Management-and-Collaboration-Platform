using Business_Layer.Models;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IAiGradingService
{
    Task<(OperationResult Result, string? Message)> RequestGradingAsync(long assignmentId, long doctorProfileId, string? instructions, DriveUploadFile? answerFile, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, AiGradingDraftDTO? Draft)> GetDraftAsync(long assignmentId, long doctorProfileId, CancellationToken cancellationToken = default);
}
