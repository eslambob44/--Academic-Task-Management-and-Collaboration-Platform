namespace Business_Layer.Models;

public class GraderGradeRequest
{
    public required string AssignmentName { get; set; }
    public string? AssignmentDescription { get; set; }
    public decimal MaxGrade { get; set; }
    public string? Instructions { get; set; }
    public GraderFile? AnswerFile { get; set; }
    public IReadOnlyList<GraderFile> Files { get; set; } = new List<GraderFile>();
    public required string StudentName { get; set; }
}
