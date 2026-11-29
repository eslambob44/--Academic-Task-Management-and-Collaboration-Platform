using System.Text.Json.Serialization;

namespace DataAccess_Layer.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SubjectDoctorRole
{
    Doctor,
    TA
}
