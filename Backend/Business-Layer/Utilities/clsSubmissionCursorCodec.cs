using System.Text.Json;
using System.Text.Json.Serialization;
using DataAccess_Layer.Models;

namespace Business_Layer.Utilities;

public static class clsSubmissionCursorCodec
{
    private sealed class CursorPayload
    {
        [JsonPropertyName("a")] public long AssignmentId { get; set; }
        [JsonPropertyName("b")] public int Bucket { get; set; }
        [JsonPropertyName("t")] public DateTime? SubmittedAtUtc { get; set; }
        [JsonPropertyName("i")] public long? SubmissionId { get; set; }
        [JsonPropertyName("n")] public string? UserName { get; set; }
        [JsonPropertyName("s")] public long? StudentId { get; set; }
    }

    public static string Encode(long assignmentId, AssignmentSubmissionCursorPosition position)
    {
        var submitted = position.Bucket == AssignmentSubmissionCursorPosition.SubmittedBucket;

        var payload = new CursorPayload
        {
            AssignmentId = assignmentId,
            Bucket = position.Bucket,
            SubmittedAtUtc = submitted ? position.SubmittedAtUtc : null,
            SubmissionId = submitted ? position.SubmissionId : null,
            UserName = submitted ? null : position.UserName,
            StudentId = submitted ? null : position.StudentId
        };

        var json = JsonSerializer.SerializeToUtf8Bytes(payload);

        return Convert.ToBase64String(json)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(
        string? cursor,
        long assignmentId,
        out AssignmentSubmissionCursorPosition position)
    {
        position = new AssignmentSubmissionCursorPosition();

        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        CursorPayload? payload;
        try
        {
            var normalized = cursor.Trim().Replace('-', '+').Replace('_', '/');
            normalized = (normalized.Length % 4) switch
            {
                2 => normalized + "==",
                3 => normalized + "=",
                0 => normalized,
                _ => string.Empty
            };

            if (normalized.Length == 0)
            {
                return false;
            }

            payload = JsonSerializer.Deserialize<CursorPayload>(Convert.FromBase64String(normalized));
        }
        catch (Exception exception) when (
            exception is FormatException or JsonException or ArgumentException)
        {
            return false;
        }

        if (payload is null || payload.AssignmentId != assignmentId)
        {
            return false;
        }

        if (payload.Bucket == AssignmentSubmissionCursorPosition.SubmittedBucket)
        {
            if (payload.SubmittedAtUtc is null || payload.SubmissionId is null)
            {
                return false;
            }

            position = new AssignmentSubmissionCursorPosition
            {
                Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
                SubmittedAtUtc = payload.SubmittedAtUtc.Value,
                SubmissionId = payload.SubmissionId.Value
            };

            return true;
        }

        if (payload.Bucket == AssignmentSubmissionCursorPosition.NotSubmittedBucket)
        {
            if (payload.UserName is null || payload.StudentId is null)
            {
                return false;
            }

            position = new AssignmentSubmissionCursorPosition
            {
                Bucket = AssignmentSubmissionCursorPosition.NotSubmittedBucket,
                UserName = payload.UserName,
                StudentId = payload.StudentId.Value
            };

            return true;
        }

        return false;
    }
}
