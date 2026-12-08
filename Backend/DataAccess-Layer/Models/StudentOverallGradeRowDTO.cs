namespace DataAccess_Layer.Models;

public class StudentOverallGradeRowDTO
{
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public decimal TotalEarned { get; set; }
    public decimal TotalMax { get; set; }
    public bool HasAnyGraded { get; set; }
}
