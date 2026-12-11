using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace api_layer.Controllers.Doctor;

[ApiController]
[Route("api/doctor")]
[Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
public class DoctorAiGradingController : ControllerBase
{
    private readonly IAssignmentService _assignmentService;

    public DoctorAiGradingController(IAssignmentService assignmentService)
    {
        _assignmentService = assignmentService;
    }

    [HttpGet("assignments/{assignmentId:long}/ai-grading")]
    [ProducesResponseType(typeof(AssignmentAiGradingPreferenceResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAiGradingPreference(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, preference) = await _assignmentService.GetAiGradingPreferenceAsync(
            assignmentId,
            profileId);

        return result.Succeeded ? Ok(preference) : Failure(result);
    }

    [HttpPost("assignments/{assignmentId:long}/ai-grading")]
    [ProducesResponseType(typeof(AssignmentAiGradingPreferenceResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateOrUpdateAiGradingPreference(
        long assignmentId,
        [FromBody] CreateAiGradingPreferenceRequest request)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, preference) = await _assignmentService.CreateOrUpdateAiGradingPreferenceAsync(
            assignmentId,
            profileId,
            request);

        if (!result.Succeeded)
        {
            return Failure(result);
        }

        return Ok(preference);
    }

    [HttpDelete("assignments/{assignmentId:long}/ai-grading")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAiGradingPreference(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var result = await _assignmentService.DeleteAiGradingPreferenceAsync(
            assignmentId,
            profileId);

        return result.Succeeded ? NoContent() : Failure(result);
    }

    [HttpGet("ai-grading/jobs/{jobId:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssignmentAiGradingJobResponseDTO>> GetJobStatus(long jobId)
    {
        if (jobId <= 0)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A valid job ID is required."
            });
        }

        if (!long.TryParse(User.FindFirstValue("profileId"), out var doctorId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid doctor profile is linked to this token."
            });
        }

        var (result, job) = await _assignmentService.GetJobStatusAsync(jobId, doctorId);

        if (!result.Succeeded)
        {
            return result.ErrorCode switch
            {
                "NotAllowed" => StatusCode(StatusCodes.Status403Forbidden, new { result.ErrorCode, result.Description }),
                "JobNotFound" or "AssignmentNotFound" => NotFound(new { result.ErrorCode, result.Description }),
                _ => BadRequest(new { result.ErrorCode, result.Description })
            };
        }

        return Ok(job);
    }

    private bool TryGetProfileId(out long profileId) =>
        long.TryParse(User.FindFirstValue("profileId"), out profileId);

    private UnauthorizedObjectResult InvalidProfile() => Unauthorized(new
    {
        ErrorCode = "InvalidProfile",
        Description = "No valid doctor profile is linked to this token."
    });

    private IActionResult Failure(OperationResult result) => result.ErrorCode switch
    {
        "NotAllowed" =>
            StatusCode(StatusCodes.Status403Forbidden, new { result.ErrorCode, result.Description }),
        "AssignmentNotFound" or "NotFound" =>
            NotFound(new { result.ErrorCode, result.Description }),
        "FileNotFound" =>
            NotFound(new { result.ErrorCode, result.Description }),
        _ => BadRequest(new { result.ErrorCode, result.Description })
    };
}