using Business_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/subject-owners")]
[Authorize]
public class EnrolledSubjectMembersController : ControllerBase
{
    private readonly IEnrolledSubject _enrolledSubject;

    public EnrolledSubjectMembersController(IEnrolledSubject enrolledSubject)
    {
        _enrolledSubject = enrolledSubject;
    }

    [HttpGet("{subjectOwnerId:long}/members")]
    [ProducesResponseType(typeof(SubjectMembersResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMembers(long subjectOwnerId)
    {
        var members = await _enrolledSubject.GetMembersByOwnerIdAsync(subjectOwnerId);
        if (members is null)
        {
            return NotFound(new
            {
                ErrorCode = "EnrolledSubjectNotFound",
                Description = "The subject owner could not be found."
            });
        }

        return Ok(members);
    }
}
