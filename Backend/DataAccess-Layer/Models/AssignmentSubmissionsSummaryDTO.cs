using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

public class AssignmentSubmissionsSummaryDTO
{
    [JsonIgnore]
    public long EnrolledSubjectId { get; set; }
    public int TotalStudents { get; set; }
    public int SubmittedCount { get; set; }
    public int GradedCount { get; set; }
}
