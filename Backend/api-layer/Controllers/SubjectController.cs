using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/admin/subjects")]
public class SubjectController : ControllerBase
{
    private readonly ISubject _subject;

    public SubjectController(ISubject subject)
    {
        _subject = subject;
    }

    [HttpGet]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SubjectResponseDTO>>> GetSubjects() =>
        Ok(await _subject.GetAllAsync());

    [HttpPost]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateSubject([FromBody] SubjectRequest request)
    {
        if (!TryGetAdminId(out var adminId))
        {
            return InvalidProfile();
        }

        var (result, subject) = await _subject.CreateAsync(
            request.Name,
            request.DepartmentIds?.ToArray() ?? Array.Empty<long>(),
            adminId,
            request.IsOpen);

        if (!result.Succeeded)
        {
            return SubjectFailure(result);
        }

        return StatusCode(StatusCodes.Status201Created, subject);
    }

    [HttpPut("{subjectId:long}")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSubject(long subjectId, [FromBody] SubjectRequest request)
    {
        var (result, subject) = await _subject.UpdateAsync(
            subjectId,
            request.Name,
            request.DepartmentIds?.ToArray() ?? Array.Empty<long>(),
            request.IsOpen);

        if (!result.Succeeded)
        {
            return SubjectFailure(result);
        }

        return Ok(subject);
    }

    [HttpDelete("{subjectId:long}")]
    [Authorize(Roles = clsSystemRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSubject(long subjectId)
    {
        var result = await _subject.SoftDeleteAsync(subjectId);

        if (!result.Succeeded)
        {
            return SubjectFailure(result);
        }

        return NoContent();
    }

    private bool TryGetAdminId(out long adminId) =>
        long.TryParse(User.FindFirstValue("profileId"), out adminId);

    private UnauthorizedObjectResult InvalidProfile() => Unauthorized(new
    {
        ErrorCode = "InvalidAdmin",
        Description = "No admin profile is linked to this token."
    });

    private IActionResult SubjectFailure(OperationResult result) =>
        result.ErrorCode is "SubjectNotFound" or "DepartmentNotFound"
            ? NotFound(new { result.ErrorCode, result.Description })
            : BadRequest(new { result.ErrorCode, result.Description });
}
