using System.Security.Claims;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/doctor/subjects")]
[Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
public class DoctorSubjectController : ControllerBase
{
    private readonly IEnrolledSubject _enrolledSubject;

    public DoctorSubjectController(IEnrolledSubject enrolledSubject)
    {
        _enrolledSubject = enrolledSubject;
    }

    [HttpGet("requests/pending")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentSubjectRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPendingRequests(
        [FromQuery] long? subjectOwnerId,
        [FromQuery] string? studentCardId)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, requests) = await _enrolledSubject.GetPendingRequestsAsync(doctorId, subjectOwnerId, studentCardId);
        return result.Succeeded ? Ok(requests) : BadRequest(new { result.ErrorCode, result.Description });
    }

    [HttpPost("requests/accept-bulk")]
    [ProducesResponseType(typeof(BulkAcceptResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> BulkAcceptRequests([FromBody] BulkAcceptStudentsRequest request)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        if (request.SubjectOwnerId.HasValue && request.SubjectOwnerId.Value <= 0)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A valid enrolled subject is required when one is specified."
            });
        }

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(
            doctorId,
            request.SubjectOwnerId,
            request.StudentCardIds);

        if (!result.Succeeded)
        {
            return result.ErrorCode == "RequestNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(response);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SubjectResponseDTO>>> GetSubjects(
        [FromQuery] string? name,
        [FromQuery] long? departmentId) =>
        Ok(await _enrolledSubject.GetDoctorSubjectsAsync(name, departmentId));

    [HttpGet("enrolled")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorEnrolledSubjectResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEnrolledSubjects()
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        return Ok(await _enrolledSubject.GetEnrolledSubjectsAsync(doctorId));
    }

    [HttpGet("with-assignment-counts")]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectWithAssignmentCount>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSubjectsWithAssignmentCounts()
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        return Ok(await _enrolledSubject.GetSubjectsWithAssignmentCountByDoctorIdAsync(doctorId));
    }

    [HttpPost("{subjectId:long}/take")]
    [ProducesResponseType(typeof(SubjectResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TakeSubject(long subjectId)
    {
        if (!long.TryParse(User.FindFirstValue("profileId"), out var doctorId))
        {
            return Unauthorized(new
            {
                ErrorCode = "InvalidProfile",
                Description = "No valid doctor profile is linked to this token."
            });
        }

        var (result, subject) = await _enrolledSubject.TakeAsync(subjectId, doctorId);
        if (!result.Succeeded)
        {
            return result.ErrorCode == "SubjectNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(subject);
    }

    [HttpGet("{subjectId:long}/doctor-candidates")]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectDoctorCandidateDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SearchDoctorCandidates(long subjectId, [FromQuery] string? name)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, candidates) = await _enrolledSubject.SearchDoctorCandidatesAsync(
            subjectId,
            doctorId,
            name ?? string.Empty);

        return result.Succeeded ? Ok(candidates) : MemberFailure(result);
    }

    [HttpPost("{subjectId:long}/doctors")]
    [ProducesResponseType(typeof(SubjectDoctorMemberResponseDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddDoctorMember(
        long subjectId,
        [FromBody] SubjectDoctorMemberRequest request)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, member) = await _enrolledSubject.AddDoctorMemberAsync(
            subjectId,
            doctorId,
            request.DoctorId,
            request.Role);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, member)
            : MemberFailure(result);
    }

    [HttpDelete("{subjectId:long}/doctors/{doctorId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveDoctorMember(long subjectId, long doctorId)
    {
        if (!TryGetDoctorId(out var actorDoctorId))
        {
            return InvalidProfile();
        }

        var result = await _enrolledSubject.RemoveDoctorMemberAsync(subjectId, actorDoctorId, doctorId);
        return result.Succeeded ? NoContent() : MemberFailure(result);
    }

    [HttpGet("{subjectId:long}/leader-candidates")]
    [ProducesResponseType(typeof(IReadOnlyList<SubjectLeaderCandidateDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SearchLeaderCandidates(
        long subjectId,
        [FromQuery] string? search)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, candidates) = await _enrolledSubject.SearchLeaderCandidatesAsync(
            subjectId,
            doctorId,
            search ?? string.Empty);

        return result.Succeeded ? Ok(candidates) : MemberFailure(result);
    }

    [HttpPost("{subjectId:long}/leaders")]
    [ProducesResponseType(typeof(SubjectLeaderResponseDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddLeader(
        long subjectId,
        [FromBody] SubjectLeaderRequest request)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, leader) = await _enrolledSubject.AddLeaderAsync(
            subjectId,
            doctorId,
            request.StudentCardId);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, leader)
            : MemberFailure(result);
    }

    [HttpDelete("{subjectId:long}/leaders/{studentCardId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveLeader(long subjectId, string studentCardId)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var result = await _enrolledSubject.RemoveLeaderAsync(subjectId, doctorId, studentCardId);
        return result.Succeeded ? NoContent() : MemberFailure(result);
    }

    [HttpPost("requests/{enrollmentId:long}/accept")]
    [ProducesResponseType(typeof(StudentSubjectRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AcceptRequest(long enrollmentId)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, request) = await _enrolledSubject.AcceptRequestAsync(enrollmentId, doctorId);
        if (!result.Succeeded)
        {
            return result.ErrorCode == "RequestNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(request);
    }

    [HttpPost("requests/{enrollmentId:long}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RejectRequest(long enrollmentId)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var result = await _enrolledSubject.RejectRequestAsync(enrollmentId, doctorId);
        if (!result.Succeeded)
        {
            return result.ErrorCode == "RequestNotFound"
                ? NotFound(new { result.ErrorCode, result.Description })
                : BadRequest(new { result.ErrorCode, result.Description });
        }

        return NoContent();
    }

    [HttpPost("requests/accept-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AcceptAllRequests()
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, acceptedEnrollmentIds) = await _enrolledSubject.AcceptAllRequestsAsync(doctorId);
        return result.Succeeded
            ? Ok(new { acceptedCount = acceptedEnrollmentIds.Count })
            : BadRequest(new { result.ErrorCode, result.Description });
    }

    [HttpGet("{subjectOwnerId:long}/students/accepted")]
    [ProducesResponseType(typeof(IReadOnlyList<AcceptedStudentResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAcceptedStudents(long subjectOwnerId)
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, students) = await _enrolledSubject.GetAcceptedStudentsAsync(subjectOwnerId, doctorId);
        return result.Succeeded ? Ok(students) : BadRequest(new { result.ErrorCode, result.Description });
    }

    [HttpGet("students/accepted")]
    [ProducesResponseType(typeof(IReadOnlyList<AcceptedStudentResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAllAcceptedStudents()
    {
        if (!TryGetDoctorId(out var doctorId))
        {
            return InvalidProfile();
        }

        var (result, students) = await _enrolledSubject.GetAllAcceptedStudentsAsync(doctorId);
        return result.Succeeded ? Ok(students) : BadRequest(new { result.ErrorCode, result.Description });
    }

    private bool TryGetDoctorId(out long doctorId) =>
        long.TryParse(User.FindFirstValue("profileId"), out doctorId);

    private UnauthorizedObjectResult InvalidProfile() => Unauthorized(new
    {
        ErrorCode = "InvalidProfile",
        Description = "No valid doctor profile is linked to this token."
    });

    private IActionResult MemberFailure(OperationResult result) => result.ErrorCode switch
    {
        "SubjectNotFound" or "DoctorNotFound" or "StudentNotFound" or "MemberNotFound" =>
            NotFound(new { result.ErrorCode, result.Description }),
        "MemberManagementForbidden" =>
            StatusCode(StatusCodes.Status403Forbidden, new { result.ErrorCode, result.Description }),
        _ => BadRequest(new { result.ErrorCode, result.Description })
    };
}
