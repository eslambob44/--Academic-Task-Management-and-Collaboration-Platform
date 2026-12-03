namespace DataAccess_Layer.Models;

public class SubjectWithAssignmentCount
{
    public long EnrolledSubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int AssignmentCount { get; set; }
}
