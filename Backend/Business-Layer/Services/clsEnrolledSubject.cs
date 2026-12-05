using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;

namespace Business_Layer.Services;

public class clsEnrolledSubject : IEnrolledSubject
{
    private readonly ISubjectRepository _subjectRepository;

    public clsEnrolledSubject(ISubjectRepository subjectRepository)
    {
        _subjectRepository = subjectRepository;
    }

    public Task<IReadOnlyList<SubjectResponseDTO>> GetDoctorSubjectsAsync(
        string? name,
        long? departmentId) =>
        _subjectRepository.GetDoctorSubjectsAsync(name, departmentId);

    public async Task<(OperationResult Result, SubjectResponseDTO? Subject)> TakeAsync(
        long subjectId,
        long doctorId)
    {
        if (subjectId <= 0 || doctorId <= 0)
        {
            return Failure("InvalidRequest", "A valid subject and doctor are required.");
        }

        var existing = await _subjectRepository.GetByIdAsync(subjectId);
        if (existing is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        if (!existing.IsOpen || existing.Status == SubjectStatus.Chosen)
        {
            return Failure("SubjectNotAvailable", "The subject is closed or has already been taken.");
        }

        if (!await _subjectRepository.TryTakeAsync(subjectId, doctorId))
        {
            return Failure("SubjectNotAvailable", "The subject is closed or has already been taken.");
        }

        var takenSubject = await _subjectRepository.GetByIdAsync(subjectId);
        return takenSubject is null
            ? Failure("SubjectNotFound", "The subject could not be found.")
            : (OperationResult.Success(), takenSubject);
    }

    public async Task<(OperationResult Result, IReadOnlyList<SubjectDoctorCandidateDTO> Candidates)>
        SearchDoctorCandidatesAsync(long subjectId, long doctorId, string name)
    {
        if (subjectId <= 0 || doctorId <= 0 || string.IsNullOrWhiteSpace(name))
        {
            return (OperationResult.Failed("InvalidRequest", "Subject, doctor and search name are required."),
                Array.Empty<SubjectDoctorCandidateDTO>());
        }

        var subject = await _subjectRepository.GetByIdAsync(subjectId);
        if (subject is null)
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."),
                Array.Empty<SubjectDoctorCandidateDTO>());
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, doctorId))
        {
            return (OperationResult.Failed(
                    "MemberManagementForbidden",
                    "Only the subject owner or an assigned doctor/TA can manage subject members."),
                Array.Empty<SubjectDoctorCandidateDTO>());
        }

        return (OperationResult.Success(), await _subjectRepository.SearchDoctorCandidatesAsync(name.Trim()));
    }

    public async Task<(OperationResult Result, SubjectDoctorMemberResponseDTO? Member)> AddDoctorMemberAsync(
        long subjectId,
        long actorDoctorId,
        long memberDoctorId,
        SubjectDoctorRole role)
    {
        if (subjectId <= 0 || actorDoctorId <= 0 || memberDoctorId <= 0 ||
            !Enum.IsDefined(typeof(SubjectDoctorRole), role))
        {
            return (OperationResult.Failed("InvalidRequest", "A valid subject, doctor and role are required."), null);
        }

        var subject = await _subjectRepository.GetByIdAsync(subjectId);
        if (subject is null)
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."), null);
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, actorDoctorId))
        {
            return (OperationResult.Failed(
                "MemberManagementForbidden",
                "Only the subject owner or an assigned doctor/TA can manage subject members."), null);
        }

        if (await _subjectRepository.GetDoctorCandidateAsync(memberDoctorId) is null)
        {
            return (OperationResult.Failed("DoctorNotFound", "The doctor could not be found."), null);
        }

        var member = await _subjectRepository.AddDoctorMemberAsync(subjectId, memberDoctorId, role);
        return member is null
            ? (OperationResult.Failed("MemberAlreadyAdded", "This member is already added to the subject."), null)
            : (OperationResult.Success(), member);
    }

    public async Task<OperationResult> RemoveDoctorMemberAsync(
        long subjectId,
        long actorDoctorId,
        long memberDoctorId)
    {
        if (subjectId <= 0 || actorDoctorId <= 0 || memberDoctorId <= 0)
        {
            return OperationResult.Failed("InvalidRequest", "A valid subject and doctor are required.");
        }

        if (await _subjectRepository.GetByIdAsync(subjectId) is null)
        {
            return OperationResult.Failed("SubjectNotFound", "The subject could not be found.");
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, actorDoctorId))
        {
            return OperationResult.Failed(
                "MemberManagementForbidden",
                "Only the subject owner or an assigned doctor/TA can manage subject members.");
        }

        return await _subjectRepository.RemoveDoctorMemberAsync(subjectId, memberDoctorId)
            ? OperationResult.Success()
            : OperationResult.Failed("MemberNotFound", "The doctor membership could not be found.");
    }

    public async Task<(OperationResult Result, IReadOnlyList<SubjectLeaderCandidateDTO> Candidates)>
        SearchLeaderCandidatesAsync(long subjectId, long doctorId, string search)
    {
        if (subjectId <= 0 || doctorId <= 0 || string.IsNullOrWhiteSpace(search))
        {
            return (OperationResult.Failed("InvalidRequest", "Subject, doctor and search text are required."),
                Array.Empty<SubjectLeaderCandidateDTO>());
        }

        var subject = await _subjectRepository.GetByIdAsync(subjectId);
        if (subject is null)
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."),
                Array.Empty<SubjectLeaderCandidateDTO>());
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, doctorId))
        {
            return (OperationResult.Failed(
                    "MemberManagementForbidden",
                    "Only the subject owner or an assigned doctor/TA can manage subject members."),
                Array.Empty<SubjectLeaderCandidateDTO>());
        }

        return (OperationResult.Success(), await _subjectRepository.SearchLeaderCandidatesAsync(search.Trim()));
    }

    public async Task<(OperationResult Result, SubjectLeaderResponseDTO? Leader)> AddLeaderAsync(
        long subjectId,
        long actorDoctorId,
        string studentCardId)
    {
        if (subjectId <= 0 || actorDoctorId <= 0 || string.IsNullOrWhiteSpace(studentCardId))
        {
            return (OperationResult.Failed(
                "InvalidRequest",
                "A valid subject, doctor and student card ID are required."), null);
        }

        var subject = await _subjectRepository.GetByIdAsync(subjectId);
        if (subject is null)
        {
            return (OperationResult.Failed("SubjectNotFound", "The subject could not be found."), null);
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, actorDoctorId))
        {
            return (OperationResult.Failed(
                "MemberManagementForbidden",
                "Only the subject owner or an assigned doctor/TA can manage subject members."), null);
        }

        var normalizedCardId = studentCardId.Trim();
        if (await _subjectRepository.GetLeaderCandidateByCardIdAsync(normalizedCardId) is null)
        {
            return (OperationResult.Failed("StudentNotFound", "The student could not be found."), null);
        }

        var leader = await _subjectRepository.AddLeaderAsync(subjectId, normalizedCardId, actorDoctorId);
        return leader is null
            ? (OperationResult.Failed("MemberAlreadyAdded", "This member is already added to the subject."), null)
            : (OperationResult.Success(), leader);
    }

    public async Task<OperationResult> RemoveLeaderAsync(
        long subjectId,
        long actorDoctorId,
        string studentCardId)
    {
        if (subjectId <= 0 || actorDoctorId <= 0 || string.IsNullOrWhiteSpace(studentCardId))
        {
            return OperationResult.Failed(
                "InvalidRequest",
                "A valid subject, doctor and student card ID are required.");
        }

        if (await _subjectRepository.GetByIdAsync(subjectId) is null)
        {
            return OperationResult.Failed("SubjectNotFound", "The subject could not be found.");
        }

        if (!await _subjectRepository.CanManageSubjectMembersAsync(subjectId, actorDoctorId))
        {
            return OperationResult.Failed(
                "MemberManagementForbidden",
                "Only the subject owner or an assigned doctor/TA can manage subject members.");
        }

        return await _subjectRepository.RemoveLeaderAsync(subjectId, studentCardId.Trim())
            ? OperationResult.Success()
            : OperationResult.Failed("MemberNotFound", "The leader assignment could not be found.");
    }

    public Task<SubjectMembersResponseDTO?> GetMembersByOwnerIdAsync(long subjectOwnerId) =>
        subjectOwnerId <= 0
            ? Task.FromResult<SubjectMembersResponseDTO?>(null)
            : _subjectRepository.GetMembersByOwnerIdAsync(subjectOwnerId);

    public Task<IReadOnlyList<DoctorEnrolledSubjectResponseDTO>> GetEnrolledSubjectsAsync(long doctorId) =>
        doctorId <= 0
            ? Task.FromResult<IReadOnlyList<DoctorEnrolledSubjectResponseDTO>>(
                Array.Empty<DoctorEnrolledSubjectResponseDTO>())
            : _subjectRepository.GetEnrolledSubjectsAsync(doctorId);

    public Task<IReadOnlyList<SubjectWithAssignmentCount>> GetSubjectsWithAssignmentCountByDoctorIdAsync(long doctorId) =>
        doctorId <= 0
            ? Task.FromResult<IReadOnlyList<SubjectWithAssignmentCount>>(
                Array.Empty<SubjectWithAssignmentCount>())
            : _subjectRepository.GetSubjectsWithAssignmentCountByDoctorIdAsync(doctorId);

    public async Task<(OperationResult Result, StudentSubjectRequestDto? Request)> RequestToJoinAsync(
        long subjectOwnerId,
        long studentId)
    {
        if (subjectOwnerId <= 0 || studentId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid subject owner and student are required."), null);
        }

        var request = await _subjectRepository.RequestToJoinAsync(subjectOwnerId, studentId);
        return request is null
            ? (OperationResult.Failed(
                    "RequestNotCreated",
                    "The subject could not be found or the student already has a request/enrollment."),
                null)
            : (OperationResult.Success(), request);
    }

    public async Task<(OperationResult Result, IReadOnlyList<StudentSubjectRequestDto> Requests)>
        GetPendingRequestsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid doctor is required."),
                Array.Empty<StudentSubjectRequestDto>());
        }

        return (OperationResult.Success(), await _subjectRepository.GetPendingRequestsAsync(doctorId));
    }

    public async Task<(OperationResult Result, StudentSubjectRequestDto? Request)> AcceptRequestAsync(
        long enrollmentId,
        long doctorId)
    {
        if (enrollmentId <= 0 || doctorId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid request and doctor are required."), null);
        }

        var request = await _subjectRepository.AcceptRequestAsync(enrollmentId, doctorId);
        return request is null
            ? (OperationResult.Failed(
                    "RequestNotFound",
                    "The request could not be found, is already accepted, or you cannot manage this subject."),
                null)
            : (OperationResult.Success(), request);
    }

    public async Task<OperationResult> RejectRequestAsync(long enrollmentId, long doctorId)
    {
        if (enrollmentId <= 0 || doctorId <= 0)
        {
            return OperationResult.Failed("InvalidRequest", "A valid request and doctor are required.");
        }

        return await _subjectRepository.RejectRequestAsync(enrollmentId, doctorId)
            ? OperationResult.Success()
            : OperationResult.Failed(
                "RequestNotFound",
                "The request could not be found, is already accepted, or you cannot manage this subject.");
    }

    public async Task<(OperationResult Result, int AcceptedCount)> AcceptAllRequestsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid doctor is required."), 0);
        }

        return (OperationResult.Success(), await _subjectRepository.AcceptAllRequestsAsync(doctorId));
    }

    public async Task<(OperationResult Result, IReadOnlyList<AcceptedStudentResponseDTO> Students)>
        GetAcceptedStudentsAsync(long subjectOwnerId, long doctorId)
    {
        if (subjectOwnerId <= 0 || doctorId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid subject owner and doctor are required."),
                Array.Empty<AcceptedStudentResponseDTO>());
        }

        return (OperationResult.Success(),
            await _subjectRepository.GetAcceptedStudentsAsync(subjectOwnerId, doctorId));
    }

    public async Task<(OperationResult Result, IReadOnlyList<AcceptedStudentResponseDTO> Students)>
        GetAllAcceptedStudentsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid doctor is required."),
                Array.Empty<AcceptedStudentResponseDTO>());
        }

        return (OperationResult.Success(),
            await _subjectRepository.GetAllAcceptedStudentsAsync(doctorId));
    }

    public async Task<(OperationResult Result, IReadOnlyList<StudentEnrolledSubjectResponseDTO> Subjects)> GetEnrolledSubjectsForStudentAsync(
        long studentId,
        string? name,
        long[]? departmentIds,
        string? status)
    {
        if (studentId <= 0)
        {
            return (OperationResult.Failed("InvalidRequest", "A valid student is required."),
                Array.Empty<StudentEnrolledSubjectResponseDTO>());
        }

        var subjects = await _subjectRepository.GetEnrolledSubjectsForStudentAsync(studentId, name, departmentIds, status);
        return (OperationResult.Success(), subjects);
    }

    private static (OperationResult Result, SubjectResponseDTO? Subject) Failure(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);
}
