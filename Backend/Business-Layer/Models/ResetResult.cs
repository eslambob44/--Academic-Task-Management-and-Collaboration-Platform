namespace Business_Layer.Models;

public class ResetResult
{
    public bool Succeeded { get; init; }
    public string? ErrorCode { get; init; }
    public string? Description { get; init; }

    public static ResetResult Success() =>
        new() { Succeeded = true };

    public static ResetResult Failed(string errorCode, string description) =>
        new() { Succeeded = false, ErrorCode = errorCode, Description = description };
}
