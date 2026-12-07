namespace DataAccess_Layer.Models;

public class BulkAcceptResultItemDTO
{
    public string StudentCardId { get; set; } = string.Empty;
    public long? EnrollmentId { get; set; }
    public string Status { get; set; } = string.Empty; // "Accepted", "AlreadyAccepted", "NoPendingRequest"
}