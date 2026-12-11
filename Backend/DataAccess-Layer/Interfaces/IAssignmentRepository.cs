using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;

namespace DataAccess_Layer.Interfaces;

public interface IAssignmentRepository
{
    Task<bool> CanDoctorCreateAsync(long enrolledSubjectId, long doctorId);
    Task<bool> IsLeaderAsync(long enrolledSubjectId, long studentId);
    Task<string?> GetSubjectNameAsync(long enrolledSubjectId);
    Task<bool> IsEnrolledSubjectActiveAsync(long enrolledSubjectId);
    Task<bool> NameExistsAsync(long enrolledSubjectId, string name);
    Task<(AssignmentResponseDTO? Assignment, bool DuplicateName)> CreateAsync(
        Assignment assignment,
        long? driveFolderRowIdToMarkUsed);
    Task<bool> SoftDeleteAsync(long assignmentId);
    Task<IReadOnlyList<AssignmentFileResponseDTO>> GetFilesByFolderAsync(long driveFolderId);
    Task<Assignment?> GetByIdAsync(long id);
    Task<AssignmentResponseDTO?> GetResponseByIdAsync(long id);
    Task<AssignmentInfoResponseDTO?> GetInfoByIdAsync(long assignmentId);
    Task<IReadOnlyList<DoctorAssignmentListItemDTO>?> GetListByEnrolledSubjectAsync(long enrolledSubjectId);
    Task<AssignmentNotificationDTO?> GetNotificationInfoAsync(long assignmentId);
    Task<IReadOnlyList<string>> GetConfirmedAcceptedStudentEmailsAsync(long enrolledSubjectId);
    Task<AssignmentSubmissionsSummaryDTO?> GetSubmissionSummaryAsync(long assignmentId);
    Task<IReadOnlyList<AssignmentSubmissionItemDTO>> GetSubmissionsPageAsync(
        long assignmentId,
        long enrolledSubjectId,
        int skip,
        int take);
    Task<IReadOnlyList<AssignmentSubmissionItemDTO>> GetSubmissionsPageAfterAsync(
        long assignmentId,
        long enrolledSubjectId,
        AssignmentSubmissionCursorPosition? position,
        int take);
    Task<AssignmentSubmissionDetailDTO?> GetSubmissionDetailByIdAsync(long assignmentId, long submissionId);
    Task<AssignmentSubmissionDetailDTO?> GetStudentSubmissionDetailAsync(long assignmentId, long studentId);
    Task<bool> UpdateGradeAsync(long submissionId, decimal grade, string? feedback, long doctorId);
    Task<SubmissionGradedNotificationDTO?> GetSubmissionGradedNotificationAsync(long submissionId);
    Task<AssignmentResponseDTO?> UpdateAsync(Assignment assignment, decimal? clampGradesTo);
    Task<FileRecord?> GetFileAsync(long assignmentId, long fileId);
    Task<bool> SetDriveFolderAsync(long assignmentId, long? driveFolderId);
    Task<FileDownloadContextDTO?> GetAssignmentFileForDownloadAsync(long enrolledSubjectId, long fileId);
    Task<SubmissionAccessDTO?> GetSubmissionAccessAsync(long submissionId);
    Task<FileDownloadContextDTO?> GetSubmissionFileAsync(long submissionId, long fileId);
    Task<bool> IsAcceptedStudentAsync(long enrolledSubjectId, long studentId);
    Task<IReadOnlyList<StudentAssignmentListItemDTO>> GetStudentAssignmentsAsync(
        long studentId,
        string? assignmentName,
        long? enrolledSubjectId,
        StudentAssignmentStatus? status);

    Task<AssignmentPdfDataDTO?> GetAssignmentPdfDataAsync(long assignmentId);
    Task<SubjectPdfDataDTO?> GetSubjectPdfDataAsync(long enrolledSubjectId);

    Task<StudentAssignmentInfoDTO?> GetStudentAssignmentInfoAsync(long assignmentId, long studentId);
    Task<StudentSubmissionStateDTO?> GetStudentSubmissionStateAsync(long assignmentId, long studentId);

    Task<AssignmentSubmission?> GetStudentSubmissionAsync(long assignmentId, long studentId);
    Task<DriveFolder?> GetSubmissionFolderAsync(long assignmentId, long studentId);
    Task<DriveFolder> CreateSubmissionFolderAsync(long assignmentId, long studentId, string uploadId, string driveFolderId);
    Task<AssignmentSubmission> CreateSubmissionAsync(AssignmentSubmission submission);
    Task<bool> UpdateSubmissionFolderAsync(long submissionId, string newFolderId);
    Task<bool> DeleteSubmissionFilesAsync(long submissionId, List<long> fileIds);
    Task<IReadOnlyList<FileRecord>> GetSubmissionFilesAsync(long submissionId);
    Task<bool> UpdateSubmissionTimestampAsync(long submissionId);

    Task<string?> GetStudentCardIdAsync(long studentId);

    Task<AssignmentAiGradingPreference?> GetByAssignmentIdAsync(long assignmentId);
    Task<AssignmentAiGradingPreference> CreateAsync(AssignmentAiGradingPreference preference);
    Task<AssignmentAiGradingPreference?> UpdateAsync(AssignmentAiGradingPreference preference);
    Task<bool> DeleteAsync(long assignmentId);

    Task<bool> HasIncompleteJobAsync(long assignmentId);
    Task<AssignmentAiGradingJob> CreateJobAsync(long assignmentId);
    Task<AssignmentAiGradingJob?> GetJobAsync(long jobId);
    Task<bool> UpdateJobAsync(AssignmentAiGradingJob job);

    // AI Grading Job methods
    Task<AssignmentAiGradingJob?> GetPendingJobAsync(long assignmentId);
    Task<IReadOnlyList<UngradedSubmissionDTO>> GetUngradedSubmissionsAsync(long assignmentId);
    Task<AssignmentSubmission?> GetSubmissionAsync(long submissionId);
    Task<Assignment?> GetAssignmentWithDetailsAsync(long assignmentId);
    Task<AssignmentAiGradingPreference?> GetAiGradingPreferenceWithModelAnswerAsync(long assignmentId);
    Task<bool> HasOtherIncompleteJobAsync(long assignmentId, long excludeJobId);

    Task<bool> FileExistsAsync(long fileId);
}
