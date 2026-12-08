namespace DataAccess_Layer.Models;

public class StudentGradeRowDTO
{
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public decimal? Grade { get; set; }
    public bool IsGraded { get; set; }
}
