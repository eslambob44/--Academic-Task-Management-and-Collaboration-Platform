using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StudentAssignmentStatus
{
    ToDo,
    Submitted,
    Graded
}