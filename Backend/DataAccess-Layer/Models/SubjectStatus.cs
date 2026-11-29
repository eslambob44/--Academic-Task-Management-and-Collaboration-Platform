using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SubjectStatus
{
    Opened,
    Closed,
    Chosen
}
