using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;

namespace DataAccess_Layer.Interfaces;

public interface ISubjectRepository
{
    Task<SubjectResponseDTO?> GetByIdAsync(long id);
    Task<IReadOnlyList<SubjectResponseDTO>> GetAllAsync();
    Task<IReadOnlyList<SubjectResponseDTO>> GetDoctorSubjectsAsync(string? name, long? departmentId);
    Task<bool> TryTakeAsync(long subjectId, long doctorId);
    Task<bool> CanManageSubjectMembersAsync(long subjectId, long doctorId);
    Task<IReadOnlyList<SubjectDoctorCandidateDTO>> SearchDoctorCandidatesAsync(string name);
    Task<SubjectDoctorCandidateDTO?> GetDoctorCandidateAsync(long doctorId);
    Task<SubjectDoctorMemberResponseDTO?> AddDoctorMemberAsync(
        long subjectId,
        long doctorId,
        SubjectDoctorRole role);
    Task<bool> RemoveDoctorMemberAsync(long subjectId, long doctorId);
    Task<IReadOnlyList<SubjectLeaderCandidateDTO>> SearchLeaderCandidatesAsync(string search);
    Task<SubjectLeaderCandidateDTO?> GetLeaderCandidateByCardIdAsync(string studentCardId);
    Task<SubjectLeaderResponseDTO?> AddLeaderAsync(
        long subjectId,
        string studentCardId,
        long doctorAcceptedId);
    Task<bool> RemoveLeaderAsync(long subjectId, string studentCardId);
    Task<SubjectMembersResponseDTO?> GetMembersByOwnerIdAsync(long subjectOwnerId);
    Task<IReadOnlyList<DoctorEnrolledSubjectResponseDTO>> GetEnrolledSubjectsAsync(long doctorId);
    Task<IReadOnlyList<SubjectWithAssignmentCount>> GetSubjectsWithAssignmentCountByDoctorIdAsync(long doctorId);

    // Student request-to-join and doctor request management.
    Task<StudentSubjectRequestDto?> RequestToJoinAsync(long subjectOwnerId, long studentId);
    Task<IReadOnlyList<StudentSubjectRequestDto>> GetPendingRequestsAsync(
        long doctorId,
        long? subjectOwnerId,
        string? studentCardId);
    Task<StudentSubjectRequestDto?> AcceptRequestAsync(long enrollmentId, long doctorId);
    Task<bool> RejectRequestAsync(long enrollmentId, long doctorId);
    Task<IReadOnlyList<long>> AcceptAllRequestsAsync(long doctorId);
    Task<BulkAcceptResultDTO?> AcceptRequestsByCardIdsAsync(
        long? subjectOwnerId,
        long doctorId,
        IReadOnlyList<string> studentCardIds);

    // Accepted students (both options).
    Task<IReadOnlyList<AcceptedStudentResponseDTO>> GetAcceptedStudentsAsync(long subjectOwnerId, long doctorId);
    Task<IReadOnlyList<AcceptedStudentResponseDTO>> GetAllAcceptedStudentsAsync(long doctorId);

    // Student enrolled subjects listing with filters.
    Task<IReadOnlyList<StudentEnrolledSubjectResponseDTO>> GetEnrolledSubjectsForStudentAsync(
        long studentId,
        string? name,
        long[]? departmentIds,
        string? status);

    Task<bool> ExistsByNameAsync(string name, long[] departmentIds, long? excludeId = null);
    Task<SubjectResponseDTO> AddAsync(SubjectDto dto);
    Task<SubjectResponseDTO?> UpdateAsync(long id, SubjectDto dto);
    Task<bool> SoftDeleteAsync(long id);

    // Enrollment acceptance notifications.
    Task<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>> GetAcceptanceNotificationInfoAsync(
        IReadOnlyList<long> enrollmentIds);
}
