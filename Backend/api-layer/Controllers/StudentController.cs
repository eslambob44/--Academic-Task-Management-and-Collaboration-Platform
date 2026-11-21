using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using api_layer.Models;

namespace api_layer.Controllers;

[ApiController]
[Route("api/student")]
public class StudentController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IStudentRegistrationService _registrationService;

    public StudentController(IAuthService authService, IStudentRegistrationService registrationService)
    {
        _authService = authService;
        _registrationService = registrationService;
    }

    [HttpPost("register")]
    [EnableRateLimiting("AuthPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register([FromBody] RegisterStudentRequest request)
    {
        var result = await _registrationService.RegisterAsync(request.UserName, request.Email, request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(new { message = "If the details are valid, a confirmation link has been sent." });
    }

    [HttpPost("resend-confirmation")]
    [EnableRateLimiting("AuthPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendConfirmation([FromBody] ResendConfirmationRequest request)
    {
        var result = await _registrationService.ResendConfirmationAsync(request.Email);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(new { message = "If the account exists and is not confirmed, a new confirmation link has been sent." });
    }

    [HttpGet("confirm-email")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail([FromQuery] long userId, [FromQuery] string token)
    {
        var result = await _registrationService.ConfirmEmailAsync(userId, token);

        if (!result.Succeeded)
        {
            return Page(
                StatusCodes.Status400BadRequest,
                "Confirmation failed",
                "This confirmation link is invalid or has expired. Please register again or request a new link.");
        }

        return Page(
            StatusCodes.Status200OK,
            "Account activated",
            "Your account has been activated successfully. You can now log in.");
    }

    private static ContentResult Page(int statusCode, string title, string message) =>
        new()
        {
            StatusCode = statusCode,
            ContentType = "text/html; charset=utf-8",
            Content = "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
                      $"<title>{title}</title></head><body><h1>{title}</h1><p>{message}</p></body></html>"
        };

    [HttpPost("login")]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<ActionResult<TokenResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request.UserNameOrEmail, request.Password, clsSystemRoles.Student);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(result.Token);
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<ActionResult<TokenResponse>> Refresh([FromBody] RefreshTokenRequest request)
    {
        var tokenResponse = await _authService.RefreshAsync(request.RefreshToken);

        if (tokenResponse is null)
        {
            return BadRequest(new { ErrorCode = "InvalidRefreshToken", Description = "The refresh token is invalid or expired." });
        }

        return Ok(tokenResponse);
    }
}
