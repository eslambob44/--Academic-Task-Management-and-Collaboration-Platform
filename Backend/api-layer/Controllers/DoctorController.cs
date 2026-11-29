using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using api_layer.Models;

namespace api_layer.Controllers;

[ApiController]
[Route("api/doctor")]
public class DoctorController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IEmailConfirmationService _emailConfirmationService;
    private readonly IDoctor _doctor;
    private readonly IDoctorManagementService _doctorManagementService;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public DoctorController(
        IAuthService authService,
        IEmailConfirmationService emailConfirmationService,
        IDoctor doctor,
        IDoctorManagementService doctorManagementService,
        IBackgroundJobClient backgroundJobClient)
    {
        _authService = authService;
        _emailConfirmationService = emailConfirmationService;
        _doctor = doctor;
        _doctorManagementService = doctorManagementService;
        _backgroundJobClient = backgroundJobClient;
    }

    [HttpGet("current")]
    [Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DoctorResponseDTO>> GetCurrentDoctor()
    {
        var profileId = User.FindFirstValue("profileId");
        if (!long.TryParse(profileId, out var id))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid doctor profile is linked to this token."
            });
        }

        var doctor = await _doctor.findById(id);
        if (doctor is null)
        {
            return NotFound(new
            {
                ErrorCode = "ProfileNotFound",
                Description = "The doctor profile could not be found."
            });
        }

        return Ok(doctor);
    }

    [HttpPut("settings/name")]
    [Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeName([FromBody] ChangeDoctorNameRequest request)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var doctorId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid doctor profile is linked to this token."
            });
        }

        var result = await _doctorManagementService.ChangeNameAsync(doctorId, request.UserName);
        if (!result.Succeeded)
        {
            return result.ErrorCode == "DoctorNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return NoContent();
    }

    [HttpPut("settings/password")]
    [Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeDoctorPasswordRequest request)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var doctorId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid doctor profile is linked to this token."
            });
        }

        var result = await _doctorManagementService.ChangePasswordAsync(
            doctorId,
            request.CurrentPassword,
            request.NewPassword);

        if (!result.Succeeded)
        {
            return result.ErrorCode == "DoctorNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return NoContent();
    }

    [HttpPost("login")]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<ActionResult<TokenResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request.UserNameOrEmail, request.Password, clsSystemRoles.Doctor);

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

    [HttpPost("logout")]
    [EnableRateLimiting("AuthPolicy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        await _authService.LogoutAsync(request.RefreshToken);
        return NoContent();
    }

    [HttpGet("confirm-email")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail([FromQuery] long userId, [FromQuery] string token)
    {
        var result = await _emailConfirmationService.ConfirmEmailAsync(userId, token);

        if (!result.Succeeded)
        {
            return Page(
                StatusCodes.Status400BadRequest,
                "Confirmation failed",
                "This confirmation link is invalid or has expired. Please contact your administrator for a new link.");
        }

        await EnqueuePasswordChangeEmail(userId);

        return Page(
            StatusCodes.Status200OK,
            "Account activated",
            "Your account has been activated successfully. You can now log in.");
    }

    private async Task EnqueuePasswordChangeEmail(long userId)
    {
        var doctor = await _doctor.findByUserId(userId);
        if (doctor is null || string.IsNullOrWhiteSpace(doctor.Email))
        {
            return;
        }

        try
        {
            _backgroundJobClient.Enqueue<IEmailSender>(emailSender => emailSender.SendAsync(
                doctor.Email,
                "Change your password",
                "For your security, please update your password after activating your account: " +
                "http://127.0.0.1:5500/forgot-password.html",
                CancellationToken.None));
        }
        catch
        {
            // Confirmation succeeds even if the password-change email cannot be queued.
        }
    }

    private static ContentResult Page(int statusCode, string title, string message) =>
        new()
        {
            StatusCode = statusCode,
            ContentType = "text/html; charset=utf-8",
            Content = "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
                      $"<title>{title}</title></head><body><h1>{title}</h1><p>{message}</p></body></html>"
        };
}
