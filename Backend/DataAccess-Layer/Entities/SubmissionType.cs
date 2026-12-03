using System.Text.Json.Serialization;

namespace DataAccess_Layer.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SubmissionType
{
    File,
    Image
}
