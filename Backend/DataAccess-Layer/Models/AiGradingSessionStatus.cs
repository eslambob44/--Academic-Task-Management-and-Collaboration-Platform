using System.Text.Json.Serialization;

namespace DataAccess_Layer.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AiGradingSessionStatus
{
    Pending = 0,
    Running = 1,
    Completed = 2,
    Stopped = 3
}
