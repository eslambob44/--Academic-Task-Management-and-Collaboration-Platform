using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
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
    private readonly IStudent _student;
    private readonly IEnrolledSubject _enrolledSubject;

    public StudentController(
        IAuthService authService,
        IStudentRegistrationService registrationService,
        IStudent student,
        IEnrolledSubject enrolledSubject)
    {
        _authService = authService;
        _registrationService = registrationService;
        _student = student;
        _enrolledSubject = enrolledSubject;
    }

    [HttpPut("settings/password")]
    [Authorize(Roles = clsSystemRoles.Student)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeStudentPasswordRequest request)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var studentId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid student profile is linked to this token."
            });
        }

        var result = await _student.ChangePasswordAsync(
            studentId,
            request.CurrentPassword,
            request.NewPassword);

        if (!result.Succeeded)
        {
            return result.ErrorCode == "StudentNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return NoContent();
    }

    [HttpGet("current")]
    [Authorize(Roles = clsSystemRoles.Student)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentDto>> GetCurrentStudent()
    {
        var profileId = User.FindFirstValue("profileId");
        if (!long.TryParse(profileId, out var id))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid student profile is linked to this token."
            });
        }

        var student = await _student.findById(id);
        if (student is null)
        {
            return NotFound(new
            {
                ErrorCode = "ProfileNotFound",
                Description = "The student profile could not be found."
            });
        }

        return Ok(student);
    }

    [HttpPost("subjects/request-to-join")]
    [Authorize(Roles = clsSystemRoles.Student)]
    [ProducesResponseType(typeof(StudentSubjectRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RequestToJoin([FromBody] StudentJoinSubjectRequest request)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var studentId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid student profile is linked to this token."
            });
        }

        var (result, joinRequest) = await _enrolledSubject.RequestToJoinAsync(request.SubjectOwnerId, studentId);
        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(joinRequest);
    }

    [HttpGet("enrolled-subjects")]
    [Authorize(Roles = clsSystemRoles.Student)]
    [ProducesResponseType(typeof(IReadOnlyList<StudentEnrolledSubjectResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEnrolledSubjects(
        [FromQuery] string? name,
        [FromQuery] string? departmentIds,
        [FromQuery] string? status)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var studentId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid student profile is linked to this token."
            });
        }

        long[]? deptIds = null;
        if (!string.IsNullOrWhiteSpace(departmentIds))
        {
            var parsed = departmentIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => long.TryParse(id.Trim(), out var parsedId) ? parsedId : (long?)null)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToArray();

            if (parsed.Length > 0)
            {
                deptIds = parsed;
            }
        }

        var (result, subjects) = await _enrolledSubject.GetEnrolledSubjectsForStudentAsync(studentId, name, deptIds, status);
        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(subjects);
    }

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register([FromBody] RegisterStudentRequest request)
    {
        var result = await _registrationService.RegisterAsync(request.UserName, request.Email, request.Password, request.StudentCardId, request.DepartmentId);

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

    [HttpPost("logout")]
    [EnableRateLimiting("AuthPolicy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        await _authService.LogoutAsync(request.RefreshToken);
        return NoContent();
    }
}
