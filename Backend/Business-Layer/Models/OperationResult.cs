namespace Business_Layer.Models;

public class OperationResult
{
    public bool Succeeded { get; init; }
    public string? ErrorCode { get; init; }
    public string? Description { get; init; }

    public static OperationResult Success() =>
        new() { Succeeded = true };

    public static OperationResult Failed(string errorCode, string description) =>
        new() { Succeeded = false, ErrorCode = errorCode, Description = description };
}
