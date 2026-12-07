using Business_Layer.Models;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IEnrolledSubject
{
    Task<IReadOnlyList<SubjectResponseDTO>> GetDoctorSubjectsAsync(string? name, long? departmentId);

    Task<(OperationResult Result, SubjectResponseDTO? Subject)> TakeAsync(long subjectId, long doctorId);

    Task<(OperationResult Result, IReadOnlyList<SubjectDoctorCandidateDTO> Candidates)> SearchDoctorCandidatesAsync(
        long subjectId,
        long doctorId,
        string name);

    Task<(OperationResult Result, SubjectDoctorMemberResponseDTO? Member)> AddDoctorMemberAsync(
        long subjectId,
        long actorDoctorId,
        long memberDoctorId,
        SubjectDoctorRole role);

    Task<OperationResult> RemoveDoctorMemberAsync(
        long subjectId,
        long actorDoctorId,
        long memberDoctorId);

    Task<(OperationResult Result, IReadOnlyList<SubjectLeaderCandidateDTO> Candidates)> SearchLeaderCandidatesAsync(
        long subjectId,
        long doctorId,
        string search);

    Task<(OperationResult Result, SubjectLeaderResponseDTO? Leader)> AddLeaderAsync(
        long subjectId,
        long actorDoctorId,
        string studentCardId);

    Task<OperationResult> RemoveLeaderAsync(
        long subjectId,
        long actorDoctorId,
        string studentCardId);

    Task<SubjectMembersResponseDTO?> GetMembersByOwnerIdAsync(long subjectOwnerId);
    Task<IReadOnlyList<DoctorEnrolledSubjectResponseDTO>> GetEnrolledSubjectsAsync(long doctorId);
    Task<IReadOnlyList<SubjectWithAssignmentCount>> GetSubjectsWithAssignmentCountByDoctorIdAsync(long doctorId);

    // Student request-to-join and doctor request management.
    Task<(OperationResult Result, StudentSubjectRequestDto? Request)> RequestToJoinAsync(
        long subjectOwnerId,
        long studentId);

    Task<(OperationResult Result, IReadOnlyList<StudentSubjectRequestDto> Requests)> GetPendingRequestsAsync(
        long doctorId,
        long? subjectOwnerId,
        string? studentCardId);

    Task<(OperationResult Result, StudentSubjectRequestDto? Request)> AcceptRequestAsync(
        long enrollmentId,
        long doctorId);

    Task<OperationResult> RejectRequestAsync(long enrollmentId, long doctorId);

    Task<(OperationResult Result, IReadOnlyList<long> AcceptedEnrollmentIds)> AcceptAllRequestsAsync(long doctorId);

    Task<(OperationResult Result, BulkAcceptResponseDTO? Response)> BulkAcceptRequestsAsync(
        long doctorId,
        long? subjectOwnerId,
        IReadOnlyList<string>? studentCardIds);

    // Accepted students (per-subject and all-subjects).
    Task<(OperationResult Result, IReadOnlyList<AcceptedStudentResponseDTO> Students)> GetAcceptedStudentsAsync(
        long subjectOwnerId,
        long doctorId);

    Task<(OperationResult Result, IReadOnlyList<AcceptedStudentResponseDTO> Students)> GetAllAcceptedStudentsAsync(
        long doctorId);

    // Student enrolled subjects listing with filters.
    Task<(OperationResult Result, IReadOnlyList<StudentEnrolledSubjectResponseDTO> Subjects)> GetEnrolledSubjectsForStudentAsync(
        long studentId,
        string? name,
        long[]? departmentIds,
        string? status);
}
