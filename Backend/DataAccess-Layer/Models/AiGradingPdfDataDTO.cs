using DataAccess_Layer.Models;

namespace DataAccess_Layer.Models;

public class AiGradingPdfDataDTO
{
    public string SubjectName { get; set; } = string.Empty;
    public string AssignmentName { get; set; } = string.Empty;
    public decimal MaxGrade { get; set; }
    public IReadOnlyList<StudentGradeRowDTO> Rows { get; set; } = new List<StudentGradeRowDTO>();
}
