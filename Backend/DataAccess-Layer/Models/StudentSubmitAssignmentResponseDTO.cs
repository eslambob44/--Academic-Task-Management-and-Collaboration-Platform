using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

public class StudentSubmitAssignmentResponseDTO
{
    public long SubmissionId { get; set; }
    public long AssignmentId { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public StudentAssignmentStatus Status { get; set; }
    
    public List<AssignmentAttachmentResponseDTO> Files { get; set; } = new();
}