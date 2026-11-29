namespace DataAccess_Layer.Models;

public class AcceptedStudentResponseDTO
{
    public long StudentId { get; set; }
    public string StudentCardId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long SubjectOwnerId { get; set; }
    public long SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
}