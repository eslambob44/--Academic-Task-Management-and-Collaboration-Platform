namespace Business_Layer.Interfaces;

public interface IAssignmentNotificationService
{
    Task SendNewAssignmentEmailsAsync(long assignmentId, CancellationToken cancellationToken = default);

    Task SendSubmissionGradedEmailAsync(long submissionId, CancellationToken cancellationToken = default);
}
