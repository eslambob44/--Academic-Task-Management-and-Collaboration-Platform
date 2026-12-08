namespace DataAccess_Layer.Models;

public class SubjectPdfDataDTO
{
    public string SubjectName { get; set; } = string.Empty;
    public List<StudentOverallGradeRowDTO> Rows { get; set; } = new();
}
