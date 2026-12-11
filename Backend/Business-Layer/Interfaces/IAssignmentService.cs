using Business_Layer.Models;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IAssignmentService
{
    Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> CreateAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        CreateAssignmentRequest request,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentResponseDTO? Assignment)> UpdateAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        UpdateAssignmentRequest request,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentInfoResponseDTO? Assignment)> GetInfoAsync(
        long assignmentId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, IReadOnlyList<DoctorAssignmentListItemDTO>? Assignments)> GetListAsync(
        long enrolledSubjectId,
        long actorProfileId,
        bool isDoctor,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentSubmissionsPageDTO? Page)> GetSubmissionsPageAsync(
        long assignmentId,
        long actorProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentSubmissionsKeysetPageDTO? Page)> GetSubmissionsKeysetPageAsync(
        long assignmentId,
        long actorProfileId,
        int pageSize,
        string? cursor,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GetSubmissionDetailAsync(
        long assignmentId,
        long submissionId,
        long actorProfileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GetStudentSubmissionDetailAsync(
        long assignmentId,
        long studentId,
        long actorProfileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentSubmissionDetailDTO? Submission)> GradeSubmissionAsync(
        long assignmentId,
        long submissionId,
        long actorProfileId,
        GradeSubmissionRequest request,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, StudentSubmissionStateDTO? State)> GetStudentSubmissionStateAsync(
        long assignmentId,
        long studentId,
        CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAsync(
        long assignmentId,
        long actorProfileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentPdfDataDTO? Data)> GetAssignmentPdfDataAsync(
        long assignmentId,
        long actorProfileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, SubjectPdfDataDTO? Data)> GetSubjectPdfDataAsync(
        long enrolledSubjectId,
        long actorProfileId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, IReadOnlyList<StudentAssignmentListItemDTO>? Assignments)> GetStudentAssignmentsAsync(
        long studentId,
        string? assignmentName,
        long? enrolledSubjectId,
        StudentAssignmentStatus? status,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, StudentAssignmentInfoDTO? Assignment)> GetStudentAssignmentInfoAsync(
        long assignmentId,
        long studentId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, StudentSubmitAssignmentResponseDTO? Submission)> SubmitAssignmentAsync(
        long assignmentId,
        long studentId,
        StudentSubmitAssignmentRequest request,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, StudentSubmitAssignmentResponseDTO? Submission)> EditSubmissionAsync(
        long assignmentId,
        long studentId,
        StudentEditSubmissionRequest request,
        CancellationToken cancellationToken = default);

    // AI Grading Preferences
    Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> GetAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default);

    Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> CreateOrUpdateAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CreateAiGradingPreferenceRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAiGradingPreferenceAsync(
        long assignmentId,
        long doctorId,
        CancellationToken cancellationToken = default);

    // AI Grading Jobs (internal + API)
    Task<AssignmentAiGradingJob?> CreateJobAsync(long assignmentId);
    Task<bool> UpdateJobAsync(long jobId, int status, int submissionGradesCount, string? errorMessage);
    Task<(OperationResult Result, AssignmentAiGradingJobResponseDTO? Job)> GetJobStatusAsync(long jobId, long doctorId, CancellationToken cancellationToken = default);

    // AI Grading Job internal wrappers
    Task<bool> ClaimJobAsync(long jobId);
    Task<bool> CompleteJobAsync(long jobId, int count);
    Task<bool> FailJobAsync(long jobId, string errorMessage);
}
