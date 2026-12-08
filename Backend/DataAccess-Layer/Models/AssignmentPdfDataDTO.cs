namespace DataAccess_Layer.Models;

public class AssignmentPdfDataDTO
{
    public string SubjectName { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public decimal MaxGrade { get; set; }
    public List<StudentGradeRowDTO> Rows { get; set; } = new();
}
