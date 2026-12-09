using DataAccess_Layer.Models;

namespace DataAccess_Layer.Entities;

public class AiGradingSession
{
    public long Id { get; set; }
    public Guid RequestId { get; set; }
    public long AssignmentId { get; set; }
    public long DoctorId { get; set; }
    public string? Instructions { get; set; }
    public AiGradingSessionStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public int TotalSubmissions { get; set; }
    public int GradedCount { get; set; }
    public string? ErrorMessage { get; set; }
    public Assignment? Assignment { get; set; }
    public Doctor? Doctor { get; set; }
}
