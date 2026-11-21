namespace Business_Layer.Models;

public class RegistrationResult
{
    public bool Succeeded { get; init; }
    public string? ErrorCode { get; init; }
    public string? Description { get; init; }

    public static RegistrationResult Success() =>
        new() { Succeeded = true };

    public static RegistrationResult Failed(string errorCode, string description) =>
        new() { Succeeded = false, ErrorCode = errorCode, Description = description };
}
