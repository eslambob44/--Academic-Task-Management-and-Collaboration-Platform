using System.Security.Claims;
using Business_Layer.Constants;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Constants;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/student")]
[Authorize(Roles = clsSystemRoles.Student)]
public class StudentAssignmentController : ControllerBase
{
    private readonly IFileService _fileService;
    private readonly IAssignmentService _assignmentService;

    public StudentAssignmentController(
        IFileService fileService,
        IAssignmentService assignmentService)
    {
        _fileService = fileService;
        _assignmentService = assignmentService;
    }

    [HttpPost("files")]
    [ProducesResponseType(typeof(FileUploadResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadFile(
        [FromForm] string uploadId,
        [FromForm] long enrolledSubjectId,
        IFormFile file)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        if (file is null || file.Length <= 0)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A file is required."
            });
        }

        if (file.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return BadRequest(new
            {
                ErrorCode = "FileTooLarge",
                Description = "The file exceeds the 25 MB limit."
            });
        }

        using var stream = file.OpenReadStream();
        var (result, uploadedFile) = await _fileService.UploadAsync(
            enrolledSubjectId,
            profileId,
            isDoctor: false,
            uploadId,
            new DriveUploadFile
            {
                FileName = file.FileName,
                MimeType = file.ContentType,
                Content = stream
            });

        return result.Succeeded ? Ok(uploadedFile) : Failure(result);
    }

    [HttpPost("assignments/{assignmentId:long}/upload")]
    [ProducesResponseType(typeof(FileUploadResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> UploadForAssignment(long assignmentId,
        [FromForm] string uploadId,
        IFormFile file)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        if (file is null || file.Length <= 0)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A file is required."
            });
        }

        if (file.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return BadRequest(new
            {
                ErrorCode = "FileTooLarge",
                Description = "The file exceeds the 25 MB limit."
            });
        }

        using var stream = file.OpenReadStream();
        var (result, uploadedFile) = await _fileService.UploadForAssignmentAsync(
            assignmentId,
            profileId,
            isDoctor: false,
            uploadId,
            new DriveUploadFile
            {
                FileName = file.FileName,
                MimeType = file.ContentType,
                Content = stream
            });

        return result.Succeeded ? Ok(uploadedFile) : Failure(result);
    }

    [HttpPost("assignments")]
    [ProducesResponseType(typeof(AssignmentResponseDTO), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateAssignment([FromBody] CreateAssignmentRequest request)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignment) = await _assignmentService.CreateAsync(
            request.EnrolledSubjectId,
            profileId,
            isDoctor: false,
            request);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, assignment)
            : Failure(result);
    }

    [HttpPut("assignments/{assignmentId:long}")]
    [ProducesResponseType(typeof(AssignmentResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAssignment(long assignmentId, [FromBody] UpdateAssignmentRequest request)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignment) = await _assignmentService.UpdateAsync(
            assignmentId,
            profileId,
            isDoctor: false,
            request);

        return result.Succeeded ? Ok(assignment) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}")]
    [ProducesResponseType(typeof(StudentAssignmentInfoDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignmentInfo(long assignmentId)
    {
        if (!TryGetProfileId(out var studentId))
        {
            return InvalidProfile();
        }

        var (result, assignment) = await _assignmentService.GetStudentAssignmentInfoAsync(
            assignmentId,
            studentId,
            CancellationToken.None);

        return result.Succeeded ? Ok(assignment) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/submission")]
    [ProducesResponseType(typeof(StudentSubmissionStateDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStudentSubmissionState(long assignmentId)
    {
        if (!TryGetProfileId(out var studentId))
        {
            return InvalidProfile();
        }

        var (result, state) = await _assignmentService.GetStudentSubmissionStateAsync(
            assignmentId,
            studentId,
            CancellationToken.None);

        return result.Succeeded ? Ok(state) : Failure(result);
    }

    [HttpGet("assignments")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentAssignmentListItemDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAssignments(
        [FromQuery] string? assignmentName,
        [FromQuery] long? enrolledSubjectId,
        [FromQuery] StudentAssignmentStatus? status)
    {
        if (!TryGetProfileId(out var studentId))
        {
            return InvalidProfile();
        }

        var (result, assignments) = await _assignmentService.GetStudentAssignmentsAsync(
            studentId, assignmentName, enrolledSubjectId, status, CancellationToken.None);

        if (!result.Succeeded)
        {
            return BadRequest(new { result.ErrorCode, result.Description });
        }

        return Ok(assignments);
    }

    [HttpPost("assignments/{assignmentId:long}/submit")]
    [ProducesResponseType(typeof(StudentSubmitAssignmentResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SubmitAssignment(long assignmentId, [FromBody] StudentSubmitAssignmentRequest request)
    {
        if (!TryGetProfileId(out var studentId))
        {
            return InvalidProfile();
        }

        if (request is null || string.IsNullOrWhiteSpace(request.UploadId))
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A valid upload ID is required."
            });
        }

        var (result, submission) = await _assignmentService.SubmitAssignmentAsync(
            assignmentId,
            studentId,
            request,
            CancellationToken.None);

        return result.Succeeded ? Ok(submission) : Failure(result);
    }

    [HttpPatch("assignments/{assignmentId:long}/submission")]
    [ProducesResponseType(typeof(StudentSubmitAssignmentResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> EditSubmission(long assignmentId, [FromBody] StudentEditSubmissionRequest request)
    {
        if (!TryGetProfileId(out var studentId))
        {
            return InvalidProfile();
        }

        if (request is null)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "Request body is required."
            });
        }

        if (string.IsNullOrWhiteSpace(request.UploadId) && (request.FileIdsToRemove is null || request.FileIdsToRemove.Count == 0))
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "Either uploadId or fileIdsToRemove must be provided."
            });
        }

        var (result, submission) = await _assignmentService.EditSubmissionAsync(
            assignmentId,
            studentId,
            request,
            CancellationToken.None);

        return result.Succeeded ? Ok(submission) : Failure(result);
    }

    [HttpPost("assignments/{assignmentId:long}/files")]
    [ProducesResponseType(typeof(AssignmentFileResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddAssignmentFile(long assignmentId, IFormFile file)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        if (file is null || file.Length <= 0)
        {
            return BadRequest(new
            {
                ErrorCode = "InvalidRequest",
                Description = "A file is required."
            });
        }

        if (file.Length > clsFileLimits.MaxFileSizeBytes)
        {
            return BadRequest(new
            {
                ErrorCode = "FileTooLarge",
                Description = "The file exceeds the 25 MB limit."
            });
        }

        using var stream = file.OpenReadStream();
        var (result, assignmentFile) = await _fileService.AddToAssignmentAsync(
            assignmentId,
            profileId,
            isDoctor: false,
            new DriveUploadFile
            {
                FileName = file.FileName,
                MimeType = file.ContentType,
                Content = stream
            });

        return result.Succeeded ? Ok(assignmentFile) : Failure(result);
    }

    [HttpDelete("assignments/{assignmentId:long}/files/{fileId:long}")]
    [ProducesResponseType(typeof(AssignmentResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAssignmentFile(long assignmentId, long fileId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignment) = await _fileService.RemoveFromAssignmentAsync(
            assignmentId,
            profileId,
            isDoctor: false,
            fileId);

        return result.Succeeded ? Ok(assignment) : Failure(result);
    }

    [HttpGet("subjects/{enrolledSubjectId:long}/files/{fileId:long}/download")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadAssignmentAttachment(long enrolledSubjectId, long fileId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, file) = await _fileService.DownloadAssignmentAttachmentAsync(
            enrolledSubjectId,
            fileId,
            profileId,
            isDoctor: false);

        return result.Succeeded ? Download(file!) : Failure(result);
    }

    [HttpGet("submissions/{submissionId:long}/files/{fileId:long}/download")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadSubmissionFile(long submissionId, long fileId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, file) = await _fileService.DownloadSubmissionFileAsync(
            submissionId,
            fileId,
            profileId,
            isDoctor: false);

        return result.Succeeded ? Download(file!) : Failure(result);
    }

    private FileContentResult Download(DriveDownloadResult file) =>
        File(
            file.Content,
            string.IsNullOrWhiteSpace(file.MimeType) ? "application/octet-stream" : file.MimeType,
            file.FileName);

    private bool TryGetProfileId(out long profileId) =>
        long.TryParse(User.FindFirstValue("profileId"), out profileId);

    private UnauthorizedObjectResult InvalidProfile() => Unauthorized(new
    {
        ErrorCode = "InvalidProfile",
        Description = "No valid student profile is linked to this token."
    });

    private IActionResult Failure(OperationResult result) => result.ErrorCode switch
    {
        "NotAllowed" =>
            StatusCode(StatusCodes.Status403Forbidden, new { result.ErrorCode, result.Description }),
        "SubjectNotFound" or "UploadNotFound" or "AssignmentNotFound" or "FileNotFound" or
            "SubmissionNotFound" =>
            NotFound(new { result.ErrorCode, result.Description }),
        "DeadlinePassed" or "AlreadySubmitted" or "UploadAlreadyUsed" =>
            StatusCode(StatusCodes.Status409Conflict, new { result.ErrorCode, result.Description }),
        _ => BadRequest(new { result.ErrorCode, result.Description })
    };
}