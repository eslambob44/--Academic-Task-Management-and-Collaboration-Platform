using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AssignmentSubmissionGradingState
{
    Graded,
    ToGrade,
    NotSubmitted
}
