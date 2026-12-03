using Business_Layer.Utilities;
using DataAccess_Layer.Models;
using Xunit;

namespace Test_Layer.Utilities;

public class clsSubmissionCursorCodecTests
{
    [Fact]
    public void Encode_ThenTryDecode_RoundTripsSubmittedPosition()
    {
        var submittedAt = new DateTime(2026, 12, 2, 10, 15, 0, DateTimeKind.Utc);
        var cursor = clsSubmissionCursorCodec.Encode(12, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
            SubmittedAtUtc = submittedAt,
            SubmissionId = 501
        });

        Assert.True(clsSubmissionCursorCodec.TryDecode(cursor, 12, out var position));
        Assert.Equal(AssignmentSubmissionCursorPosition.SubmittedBucket, position.Bucket);
        Assert.Equal(submittedAt, position.SubmittedAtUtc);
        Assert.Equal(501, position.SubmissionId);
    }

    [Fact]
    public void Encode_ThenTryDecode_RoundTripsNotSubmittedPosition()
    {
        var cursor = clsSubmissionCursorCodec.Encode(12, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.NotSubmittedBucket,
            UserName = "samlee",
            StudentId = 42
        });

        Assert.True(clsSubmissionCursorCodec.TryDecode(cursor, 12, out var position));
        Assert.Equal(AssignmentSubmissionCursorPosition.NotSubmittedBucket, position.Bucket);
        Assert.Equal("samlee", position.UserName);
        Assert.Equal(42, position.StudentId);
    }

    [Fact]
    public void Encode_ProducesUrlSafeBase64()
    {
        var cursor = clsSubmissionCursorCodec.Encode(12, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
            SubmittedAtUtc = DateTime.UtcNow,
            SubmissionId = 501
        });

        Assert.DoesNotContain('+', cursor);
        Assert.DoesNotContain('/', cursor);
        Assert.DoesNotContain('=', cursor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-cursor")]
    [InlineData("!!!")]
    public void TryDecode_ReturnsFalse_ForMalformedCursor(string? cursor)
    {
        Assert.False(clsSubmissionCursorCodec.TryDecode(cursor, 12, out _));
    }

    [Fact]
    public void TryDecode_ReturnsFalse_WhenAssignmentIdDiffers()
    {
        var cursor = clsSubmissionCursorCodec.Encode(12, new AssignmentSubmissionCursorPosition
        {
            Bucket = AssignmentSubmissionCursorPosition.SubmittedBucket,
            SubmittedAtUtc = DateTime.UtcNow,
            SubmissionId = 501
        });

        Assert.False(clsSubmissionCursorCodec.TryDecode(cursor, 13, out _));
    }

    [Fact]
    public void TryDecode_ReturnsFalse_WhenSubmittedPayloadLacksKeys()
    {
        var cursor = Base64Url("{\"a\":12,\"b\":0}");

        Assert.False(clsSubmissionCursorCodec.TryDecode(cursor, 12, out _));
    }

    [Fact]
    public void TryDecode_ReturnsFalse_WhenBucketIsUnknown()
    {
        var cursor = Base64Url("{\"a\":12,\"b\":7}");

        Assert.False(clsSubmissionCursorCodec.TryDecode(cursor, 12, out _));
    }

    private static string Base64Url(string json) =>
        Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
