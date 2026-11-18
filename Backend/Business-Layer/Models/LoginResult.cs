namespace Business_Layer.Models;

public class LoginResult
{
    public bool Succeeded { get; init; }
    public string? ErrorCode { get; init; }
    public string? Description { get; init; }
    public TokenResponse? Token { get; init; }

    public static LoginResult Success(TokenResponse token) =>
        new() { Succeeded = true, Token = token };

    public static LoginResult Failed(string errorCode, string description) =>
        new() { Succeeded = false, ErrorCode = errorCode, Description = description };
}
