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
[Route("api/doctor")]
[Authorize(Roles = clsSystemRoles.Doctor, Policy = "NotDeleted")]
public class DoctorAssignmentController : ControllerBase
{
    private readonly IFileService _fileService;
    private readonly IAssignmentService _assignmentService;
    private readonly IPdfGenerationService _pdfGenerationService;
    private readonly IAiGradingService _aiGradingService;

    public DoctorAssignmentController(
        IFileService fileService,
        IAssignmentService assignmentService,
        IPdfGenerationService pdfGenerationService,
        IAiGradingService aiGradingService)
    {
        _fileService = fileService;
        _assignmentService = assignmentService;
        _pdfGenerationService = pdfGenerationService;
        _aiGradingService = aiGradingService;
    }

    [HttpGet("assignments/{assignmentId:long}/ai-grade")]
    [ProducesResponseType(typeof(AiGradingDraftDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAiGradingDraft(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, draft) = await _aiGradingService.GetDraftAsync(assignmentId, profileId);

        return result.Succeeded ? Ok(draft) : Failure(result);
    }

    [HttpPost("assignments/{assignmentId:long}/ai-grade")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RequestAiGrading(
        long assignmentId,
        [FromForm] string? instructions,
        IFormFile? answerFile)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        DriveUploadFile? driveFile = null;
        if (answerFile is not null)
        {
            if (answerFile.Length <= 0)
            {
                return BadRequest(new { ErrorCode = "InvalidRequest", Description = "The file is empty." });
            }

            if (answerFile.Length > clsFileLimits.MaxFileSizeBytes)
            {
                return BadRequest(new { ErrorCode = "FileTooLarge", Description = "The file exceeds the 25 MB limit." });
            }

            using var stream = answerFile.OpenReadStream();
            driveFile = new DriveUploadFile
            {
                FileName = answerFile.FileName,
                MimeType = answerFile.ContentType,
                Content = stream
            };
        }

        var (result, message) = await _aiGradingService.RequestGradingAsync(
            assignmentId, profileId, instructions, driveFile);

        return result.Succeeded ? Ok(new { message }) : Failure(result);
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
            isDoctor: true,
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
            isDoctor: true,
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
            isDoctor: true,
            request);

        return result.Succeeded ? Ok(assignment) : Failure(result);
    }

    [HttpDelete("assignments/{assignmentId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAssignment(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var result = await _assignmentService.DeleteAsync(assignmentId, profileId);

        return result.Succeeded ? NoContent() : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}")]
    [ProducesResponseType(typeof(AssignmentInfoResponseDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignmentInfo(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignment) = await _assignmentService.GetInfoAsync(
            assignmentId,
            profileId,
            isDoctor: true);

        return result.Succeeded ? Ok(assignment) : Failure(result);
    }

    [HttpGet("subjects/{enrolledSubjectId:long}/assignments")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorAssignmentListItemDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignments(long enrolledSubjectId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignments) = await _assignmentService.GetListAsync(
            enrolledSubjectId,
            profileId,
            isDoctor: true);

        return result.Succeeded ? Ok(assignments) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/submissions")]
    [ProducesResponseType(typeof(AssignmentSubmissionsPageDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignmentSubmissions(
        long assignmentId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignmentSubmissions) = await _assignmentService.GetSubmissionsPageAsync(
            assignmentId,
            profileId,
            page,
            pageSize);

        return result.Succeeded ? Ok(assignmentSubmissions) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/submissions/keyset")]
    [ProducesResponseType(typeof(AssignmentSubmissionsKeysetPageDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignmentSubmissionsKeyset(
        long assignmentId,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? cursor = null)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, assignmentSubmissions) = await _assignmentService.GetSubmissionsKeysetPageAsync(
            assignmentId,
            profileId,
            pageSize,
            cursor);

        return result.Succeeded ? Ok(assignmentSubmissions) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/submissions/{submissionId:long}")]
    [ProducesResponseType(typeof(AssignmentSubmissionDetailDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubmissionDetail(long assignmentId, long submissionId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, submission) = await _assignmentService.GetSubmissionDetailAsync(
            assignmentId,
            submissionId,
            profileId);

        return result.Succeeded ? Ok(submission) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/students/{studentId:long}")]
    [ProducesResponseType(typeof(AssignmentSubmissionDetailDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStudentSubmissionDetail(long assignmentId, long studentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, submission) = await _assignmentService.GetStudentSubmissionDetailAsync(
            assignmentId,
            studentId,
            profileId);

        return result.Succeeded ? Ok(submission) : Failure(result);
    }

    [HttpPut("assignments/{assignmentId:long}/submissions/{submissionId:long}/grade")]
    [ProducesResponseType(typeof(AssignmentSubmissionDetailDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GradeSubmission(
        long assignmentId,
        long submissionId,
        [FromBody] GradeSubmissionRequest request)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, submission) = await _assignmentService.GradeSubmissionAsync(
            assignmentId,
            submissionId,
            profileId,
            request);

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
            isDoctor: true,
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
            isDoctor: true,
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
            isDoctor: true);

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
            isDoctor: true);

        return result.Succeeded ? Download(file!) : Failure(result);
    }

    [HttpGet("assignments/{assignmentId:long}/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssignmentPdf(long assignmentId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, data) = await _assignmentService.GetAssignmentPdfDataAsync(assignmentId, profileId);
        if (!result.Succeeded || data is null)
        {
            return Failure(result);
        }

        var pdf = _pdfGenerationService.GenerateAssignmentPdf(data);
        var fileName = SanitizeFileName(data.SubjectName + "-" + data.AssignmentName) + ".pdf";
        return File(pdf, "application/pdf", fileName);
    }

    [HttpGet("subjects/{enrolledSubjectId:long}/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubjectPdf(long enrolledSubjectId)
    {
        if (!TryGetProfileId(out var profileId))
        {
            return InvalidProfile();
        }

        var (result, data) = await _assignmentService.GetSubjectPdfDataAsync(enrolledSubjectId, profileId);
        if (!result.Succeeded || data is null)
        {
            return Failure(result);
        }

        var pdf = _pdfGenerationService.GenerateSubjectPdf(data);
        var fileName = SanitizeFileName(data.SubjectName) + ".pdf";
        return File(pdf, "application/pdf", fileName);
    }

    private FileContentResult Download(DriveDownloadResult file) =>
        File(
            file.Content,
            string.IsNullOrWhiteSpace(file.MimeType) ? "application/octet-stream" : file.MimeType,
            file.FileName);

    private static string SanitizeFileName(string value)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? "report" : value.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new System.Text.StringBuilder(trimmed.Length);

        foreach (var character in trimmed)
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        return builder.ToString();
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
        "SubjectNotFound" or "UploadNotFound" or "AssignmentNotFound" or "FileNotFound" or
            "SubmissionNotFound" or "StudentNotFound" =>
            NotFound(new { result.ErrorCode, result.Description }),
        "AiGradingInProgress" =>
            StatusCode(StatusCodes.Status409Conflict, new { result.ErrorCode, result.Description }),
        "GradingStartFailed" =>
            StatusCode(StatusCodes.Status500InternalServerError, new { result.ErrorCode, result.Description }),
        "NothingToGrade" or "DownloadFailed" or "UploadFailed" or "InvalidGrade" or "InvalidRequest" =>
            BadRequest(new { result.ErrorCode, result.Description }),
        _ => BadRequest(new { result.ErrorCode, result.Description })
    };
}
