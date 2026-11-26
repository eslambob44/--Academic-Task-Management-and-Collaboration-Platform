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
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IDoctorRegistrationService _doctorRegistrationService;
    private readonly IDoctor _doctor;
    private readonly IAdmin _admin;
    private readonly IDoctorManagementService _doctorManagementService;

    public AdminController(
        IAuthService authService,
        IDoctorRegistrationService doctorRegistrationService,
        IDoctor doctor,
        IAdmin admin,
        IDoctorManagementService doctorManagementService)
    {
        _authService = authService;
        _doctorRegistrationService = doctorRegistrationService;
        _doctor = doctor;
        _admin = admin;
        _doctorManagementService = doctorManagementService;
    }
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [HttpPost("login")]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<ActionResult<TokenResponse>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request.UserNameOrEmail, request.Password, clsSystemRoles.Admin);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(result.Token);
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("AuthPolicy")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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

    [HttpPost("doctors")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddDoctor([FromBody] AddDoctorRequest request)
    {
        var profileId = User.FindFirstValue("profileId");
        if (!long.TryParse(profileId, out var adminId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidAdmin",
                Description = "No admin profile is linked to this token."
            });
        }

        var result = await _doctorRegistrationService.AddDoctorAsync(
            adminId,
            request.UserName,
            request.Email,
            request.Password,
            request.DepartmentId);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(new { message = "If the details are valid, a confirmation link has been sent." });
    }

    [HttpGet("current")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminDto>> GetCurrentAdmin()
    {
        var profileId = User.FindFirstValue("profileId");
        if (!long.TryParse(profileId, out var id))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid admin profile is linked to this token."
            });
        }

        var admin = await _admin.findById(id);
        if (admin is null)
        {
            return NotFound(new
            {
                ErrorCode = "ProfileNotFound",
                Description = "The admin profile could not be found."
            });
        }

        return Ok(admin);
    }

    [HttpGet("doctors")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<DoctorResponseDTO>>> ListDoctors()
    {
        return Ok(await _doctor.getAll());
    }

    [HttpPost("doctors/{doctorId:long}/resend-confirmation")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResendConfirmation(long doctorId)
    {
        var result = await _doctorRegistrationService.ResendConfirmationAsync(doctorId);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(new { message = "A new confirmation link has been sent to the doctor." });
    }

    [HttpPut("doctors/{doctorId:long}")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDoctor(
        long doctorId,
        [FromBody] UpdateDoctorRequest request)
    {
        var result = await _doctorManagementService.UpdateAsync(
            doctorId,
            request.UserName,
            request.Email,
            request.DepartmentId);

        if (!result.Succeeded)
        {
            return DoctorFailure(result);
        }

        var doctor = await _doctor.findById(doctorId);
        return Ok(doctor);
    }

    [HttpDelete("doctors/{doctorId:long}")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDoctor(long doctorId)
    {
        var result = await _doctorManagementService.SoftDeleteAsync(doctorId);

        if (!result.Succeeded)
        {
            return DoctorFailure(result);
        }

        return NoContent();
    }

    private IActionResult DoctorFailure(OperationResult result) =>
        result.ErrorCode is "DoctorNotFound" or "DepartmentNotFound"
            ? NotFound(new { result.ErrorCode, result.Description })
            : BadRequest(new { result.ErrorCode, result.Description });
}
