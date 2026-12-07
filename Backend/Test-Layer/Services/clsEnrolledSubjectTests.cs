using Business_Layer.Interfaces;
using Business_Layer.Models;
using Business_Layer.Services;
using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Hangfire;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsEnrolledSubjectTests
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IEnrollmentNotificationService _notificationService;
    private readonly clsEnrolledSubject _enrolledSubject;

    public clsEnrolledSubjectTests()
    {
        _subjectRepository = Substitute.For<ISubjectRepository>();
        _backgroundJobClient = Substitute.For<IBackgroundJobClient>();
        _notificationService = Substitute.For<IEnrollmentNotificationService>();
        _enrolledSubject = new clsEnrolledSubject(_subjectRepository, _backgroundJobClient, _notificationService);
    }

    [Fact]
    public async Task GetDoctorSubjectsAsync_ForwardsBothFilters()
    {
        IReadOnlyList<SubjectResponseDTO> subjects = new List<SubjectResponseDTO>
        {
            new() { Id = 1, Name = "Embedded Systems", Status = SubjectStatus.Opened }
        };
        _subjectRepository.GetDoctorSubjectsAsync("Embedded", 4).Returns(Task.FromResult(subjects));

        var result = await _enrolledSubject.GetDoctorSubjectsAsync("Embedded", 4);

        Assert.Same(subjects, result);
        await _subjectRepository.Received(1).GetDoctorSubjectsAsync("Embedded", 4);
    }

    [Fact]
    public async Task TakeAsync_ReturnsChosenSubject_WhenSubjectIsAvailable()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(
                Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
                {
                    Id = 5,
                    Name = "Embedded Systems",
                    IsOpen = true,
                    Status = SubjectStatus.Opened
                }),
                Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
                {
                    Id = 5,
                    Name = "Embedded Systems",
                    IsOpen = true,
                    Status = SubjectStatus.Chosen
                }));
        _subjectRepository.TryTakeAsync(5, 9).Returns(Task.FromResult(true));

        var (result, subject) = await _enrolledSubject.TakeAsync(5, 9);

        Assert.True(result.Succeeded);
        Assert.NotNull(subject);
        Assert.Equal(SubjectStatus.Chosen, subject!.Status);
        await _subjectRepository.Received(1).TryTakeAsync(5, 9);
    }

    [Theory]
    [InlineData(false, SubjectStatus.Closed)]
    [InlineData(true, SubjectStatus.Chosen)]
    public async Task TakeAsync_ReturnsSubjectNotAvailable_WhenSubjectCannotBeTaken(
        bool isOpen,
        SubjectStatus status)
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
            {
                Id = 5,
                IsOpen = isOpen,
                Status = status
            }));

        var (result, subject) = await _enrolledSubject.TakeAsync(5, 9);

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotAvailable", result.ErrorCode);
        Assert.Null(subject);
        await _subjectRepository.DidNotReceive().TryTakeAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task TakeAsync_ReturnsSubjectNotAvailable_WhenAnotherDoctorTakesItFirst()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
            {
                Id = 5,
                IsOpen = true,
                Status = SubjectStatus.Opened
            }));
        _subjectRepository.TryTakeAsync(5, 9).Returns(Task.FromResult(false));

        var (result, subject) = await _enrolledSubject.TakeAsync(5, 9);

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotAvailable", result.ErrorCode);
        Assert.Null(subject);
    }

    [Fact]
    public async Task SearchDoctorCandidatesAsync_ReturnsMatchesForSubjectManager()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        IReadOnlyList<SubjectDoctorCandidateDTO> candidates = new List<SubjectDoctorCandidateDTO>
        {
            new() { DoctorId = 12, Name = "Alex Smith", Email = "alex@example.com" }
        };
        _subjectRepository.SearchDoctorCandidatesAsync("Alex")
            .Returns(Task.FromResult(candidates));

        var (result, matches) = await _enrolledSubject.SearchDoctorCandidatesAsync(5, 9, "Alex");

        Assert.True(result.Succeeded);
        Assert.Same(candidates, matches);
        await _subjectRepository.Received(1).SearchDoctorCandidatesAsync("Alex");
    }

    [Fact]
    public async Task SearchCandidates_ReturnsForbidden_WhenDoctorIsNotSubjectManager()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(false));

        var (result, candidates) = await _enrolledSubject.SearchDoctorCandidatesAsync(5, 9, "Alex");

        Assert.False(result.Succeeded);
        Assert.Equal("MemberManagementForbidden", result.ErrorCode);
        Assert.Empty(candidates);
        await _subjectRepository.DidNotReceive().SearchDoctorCandidatesAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task SearchLeaderCandidatesAsync_ForwardsSingleSearchTermForSubjectManager()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        IReadOnlyList<SubjectLeaderCandidateDTO> candidates = new List<SubjectLeaderCandidateDTO>
        {
            new() { Name = "Sam Lee", StudentCardId = "231600348" }
        };
        _subjectRepository.SearchLeaderCandidatesAsync("231600")
            .Returns(Task.FromResult(candidates));

        var (result, matches) = await _enrolledSubject.SearchLeaderCandidatesAsync(5, 9, "231600");

        Assert.True(result.Succeeded);
        Assert.Same(candidates, matches);
        await _subjectRepository.Received(1).SearchLeaderCandidatesAsync("231600");
    }

    [Fact]
    public async Task AddDoctorMemberAsync_ReturnsCreatedMembership()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.GetDoctorCandidateAsync(12)
            .Returns(Task.FromResult<SubjectDoctorCandidateDTO?>(new SubjectDoctorCandidateDTO
            {
                DoctorId = 12,
                Name = "Alex Smith",
                Email = "alex@example.com"
            }));
        var created = new SubjectDoctorMemberResponseDTO
        {
            Id = 2,
            EnrolledSubjectId = 5,
            DoctorId = 12,
            Name = "Alex Smith",
            Email = "alex@example.com",
            Role = SubjectDoctorRole.TA
        };
        _subjectRepository.AddDoctorMemberAsync(5, 12, SubjectDoctorRole.TA)
            .Returns(Task.FromResult<SubjectDoctorMemberResponseDTO?>(created));

        var (result, member) = await _enrolledSubject.AddDoctorMemberAsync(5, 9, 12, SubjectDoctorRole.TA);

        Assert.True(result.Succeeded);
        Assert.Same(created, member);
    }

    [Fact]
    public async Task AddDoctorMemberAsync_ReturnsMemberAlreadyAdded_WhenDuplicate()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.GetDoctorCandidateAsync(12)
            .Returns(Task.FromResult<SubjectDoctorCandidateDTO?>(new SubjectDoctorCandidateDTO
            {
                DoctorId = 12,
                Name = "Alex Smith",
                Email = "alex@example.com"
            }));
        _subjectRepository.AddDoctorMemberAsync(5, 12, SubjectDoctorRole.Doctor)
            .Returns(Task.FromResult<SubjectDoctorMemberResponseDTO?>(null));

        var (result, member) = await _enrolledSubject.AddDoctorMemberAsync(5, 9, 12, SubjectDoctorRole.Doctor);

        Assert.False(result.Succeeded);
        Assert.Equal("MemberAlreadyAdded", result.ErrorCode);
        Assert.Null(member);
    }

    [Fact]
    public async Task RemoveDoctorMemberAsync_RemovesMembership_WhenActorManagesSubject()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.RemoveDoctorMemberAsync(5, 12).Returns(Task.FromResult(true));

        var result = await _enrolledSubject.RemoveDoctorMemberAsync(5, 9, 12);

        Assert.True(result.Succeeded);
        await _subjectRepository.Received(1).RemoveDoctorMemberAsync(5, 12);
    }

    [Fact]
    public async Task RemoveDoctorMemberAsync_ReturnsForbidden_WhenActorDoesNotManageSubject()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(false));

        var result = await _enrolledSubject.RemoveDoctorMemberAsync(5, 9, 12);

        Assert.False(result.Succeeded);
        Assert.Equal("MemberManagementForbidden", result.ErrorCode);
        await _subjectRepository.DidNotReceive().RemoveDoctorMemberAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task AddLeaderAsync_ReturnsAcceptedLeaderMembership()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.GetLeaderCandidateByCardIdAsync("231600348")
            .Returns(Task.FromResult<SubjectLeaderCandidateDTO?>(new SubjectLeaderCandidateDTO
            {
                StudentCardId = "231600348",
                Name = "Sam Lee"
            }));
        var created = new SubjectLeaderResponseDTO
        {
            Id = 3,
            EnrolledSubjectId = 5,
            StudentId = 17,
            StudentCardId = "231600348",
            Name = "Sam Lee",
            EnrollmentId = 4,
            IsAccepted = true,
            DoctorAcceptedId = 9
        };
        _subjectRepository.AddLeaderAsync(5, "231600348", 9)
            .Returns(Task.FromResult<SubjectLeaderResponseDTO?>(created));

        var (result, leader) = await _enrolledSubject.AddLeaderAsync(5, 9, "231600348");

        Assert.True(result.Succeeded);
        Assert.Same(created, leader);
        Assert.True(leader!.IsAccepted);
        Assert.Equal(9, leader.DoctorAcceptedId);
    }

    [Fact]
    public async Task AddLeaderAsync_ReturnsMemberAlreadyAdded_WhenDuplicate()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.GetLeaderCandidateByCardIdAsync("231600348")
            .Returns(Task.FromResult<SubjectLeaderCandidateDTO?>(new SubjectLeaderCandidateDTO
            {
                StudentCardId = "231600348",
                Name = "Sam Lee"
            }));
        _subjectRepository.AddLeaderAsync(5, "231600348", 9)
            .Returns(Task.FromResult<SubjectLeaderResponseDTO?>(null));

        var (result, leader) = await _enrolledSubject.AddLeaderAsync(5, 9, "231600348");

        Assert.False(result.Succeeded);
        Assert.Equal("MemberAlreadyAdded", result.ErrorCode);
        Assert.Null(leader);
    }

    [Fact]
    public async Task RemoveLeaderAsync_TrimsCardIdAndRemovesAssignment_WhenActorManagesSubject()
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO { Id = 5 }));
        _subjectRepository.CanManageSubjectMembersAsync(5, 9).Returns(Task.FromResult(true));
        _subjectRepository.RemoveLeaderAsync(5, "231600348").Returns(Task.FromResult(true));

        var result = await _enrolledSubject.RemoveLeaderAsync(5, 9, " 231600348 ");

        Assert.True(result.Succeeded);
        await _subjectRepository.Received(1).RemoveLeaderAsync(5, "231600348");
    }

    [Fact]
    public async Task GetMembersByOwnerIdAsync_ReturnsSeparateMemberLists()
    {
        var members = new SubjectMembersResponseDTO
        {
            Doctors = new List<SubjectMemberDoctorDTO>
            {
                new() { DoctorId = 4, IsOwner = true, Name = "Owner Doctor", Email = "owner@example.com" },
                new() { DoctorId = 5, Name = "Added Doctor", Email = "added@example.com" }
            },
            Tas = new List<SubjectMemberDoctorDTO>
            {
                new() { DoctorId = 6, Name = "Teaching Assistant", Email = "ta@example.com" }
            },
            Leaders = new List<SubjectLeaderCandidateDTO>
            {
                new() { Name = "Student Leader", StudentCardId = "231600348" }
            }
        };
        _subjectRepository.GetMembersByOwnerIdAsync(21)
            .Returns(Task.FromResult<SubjectMembersResponseDTO?>(members));

        var result = await _enrolledSubject.GetMembersByOwnerIdAsync(21);

        Assert.Same(members, result);
        Assert.Equal(2, result!.Doctors.Count);
        Assert.Equal(4, result.Doctors[0].DoctorId);
        Assert.True(result.Doctors[0].IsOwner);
        Assert.Single(result.Tas);
        Assert.Single(result.Leaders);
    }

    [Fact]
    public async Task GetMembersByOwnerIdAsync_ReturnsNull_WhenOwnerIdIsInvalid()
    {
        var result = await _enrolledSubject.GetMembersByOwnerIdAsync(0);

        Assert.Null(result);
        await _subjectRepository.DidNotReceive().GetMembersByOwnerIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetEnrolledSubjectsAsync_ReturnsSubjectsForDoctor()
    {
        IReadOnlyList<DoctorEnrolledSubjectResponseDTO> subjects = new List<DoctorEnrolledSubjectResponseDTO>
        {
            new()
            {
                SubjectId = 12,
                Name = "Embedded Systems",
                DepartmentNames = new List<string> { "Computer Engineering" },
                SubjectOwnerId = 8,
                Doctors = new List<SubjectMemberDoctorDTO>
                {
                    new() { Name = "Doctor Name", Email = "doctor@example.com" }
                },
                Tas = new List<SubjectMemberDoctorDTO>
                {
                    new() { Name = "TA Name", Email = "ta@example.com" }
                },
                Leaders = new List<SubjectLeaderCandidateDTO>
                {
                    new() { Name = "Student Name", StudentCardId = "231600348" }
                }
            }
        };
        _subjectRepository.GetEnrolledSubjectsAsync(9).Returns(Task.FromResult(subjects));

        var result = await _enrolledSubject.GetEnrolledSubjectsAsync(9);

        Assert.Same(subjects, result);
        Assert.Equal(12, result[0].SubjectId);
        Assert.Equal("Embedded Systems", result[0].Name);
        Assert.Equal(new[] { "Computer Engineering" }, result[0].DepartmentNames);
        Assert.Equal(8, result[0].SubjectOwnerId);
        Assert.Single(result[0].Doctors);
        Assert.Single(result[0].Tas);
        Assert.Single(result[0].Leaders);
        await _subjectRepository.Received(1).GetEnrolledSubjectsAsync(9);
    }

    [Fact]
    public async Task GetEnrolledSubjectsAsync_ReturnsEmpty_WhenDoctorIdIsInvalid()
    {
        var result = await _enrolledSubject.GetEnrolledSubjectsAsync(0);

        Assert.Empty(result);
        await _subjectRepository.DidNotReceive().GetEnrolledSubjectsAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task RequestToJoinAsync_ReturnsInvalidRequest_WhenSubjectOwnerIdIsInvalid()
    {
        var (result, request) = await _enrolledSubject.RequestToJoinAsync(0, 17);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(request);
        await _subjectRepository.DidNotReceive()
            .RequestToJoinAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task RequestToJoinAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid()
    {
        var (result, request) = await _enrolledSubject.RequestToJoinAsync(8, 0);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(request);
        await _subjectRepository.DidNotReceive()
            .RequestToJoinAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task RequestToJoinAsync_ReturnsRequestNotCreated_WhenRepositoryReturnsNull()
    {
        _subjectRepository.RequestToJoinAsync(8, 17)
            .Returns(Task.FromResult<StudentSubjectRequestDto?>(null));

        var (result, request) = await _enrolledSubject.RequestToJoinAsync(8, 17);

        Assert.False(result.Succeeded);
        Assert.Equal("RequestNotCreated", result.ErrorCode);
        Assert.Null(request);
        await _subjectRepository.Received(1).RequestToJoinAsync(8, 17);
    }

    [Fact]
    public async Task RequestToJoinAsync_ReturnsRequest_OnSuccess()
    {
        var created = new StudentSubjectRequestDto
        {
            EnrollmentId = 4,
            SubjectOwnerId = 8,
            SubjectId = 12,
            StudentId = 17,
            StudentCardId = "231600348",
            Name = "Sam Lee"
        };
        _subjectRepository.RequestToJoinAsync(8, 17)
            .Returns(Task.FromResult<StudentSubjectRequestDto?>(created));

        var (result, request) = await _enrolledSubject.RequestToJoinAsync(8, 17);

        Assert.True(result.Succeeded);
        Assert.Same(created, request);
        await _subjectRepository.Received(1).RequestToJoinAsync(8, 17);
    }

    [Fact]
    public async Task GetPendingRequestsAsync_ReturnsInvalidRequest_WhenDoctorIdIsInvalid()
    {
        var (result, requests) = await _enrolledSubject.GetPendingRequestsAsync(0, null, null);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Empty(requests);
        await _subjectRepository.DidNotReceive().GetPendingRequestsAsync(Arg.Any<long>(), Arg.Any<long?>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task GetPendingRequestsAsync_ReturnsRequests_ForValidDoctor()
    {
        IReadOnlyList<StudentSubjectRequestDto> requests = new List<StudentSubjectRequestDto>
        {
            new()
            {
                EnrollmentId = 4,
                SubjectOwnerId = 8,
                SubjectId = 12,
                StudentId = 17,
                StudentCardId = "231600348",
                Name = "Sam Lee"
            }
        };
        _subjectRepository.GetPendingRequestsAsync(9, null, null).Returns(Task.FromResult(requests));

        var (result, returned) = await _enrolledSubject.GetPendingRequestsAsync(9, null, null);

        Assert.True(result.Succeeded);
        Assert.Same(requests, returned);
        await _subjectRepository.Received(1).GetPendingRequestsAsync(9, null, null);
    }

    [Fact]
    public async Task GetPendingRequestsAsync_ForwardsSubjectOwnerIdFilter()
    {
        IReadOnlyList<StudentSubjectRequestDto> requests = new List<StudentSubjectRequestDto>
        {
            new()
            {
                EnrollmentId = 4,
                SubjectOwnerId = 8,
                SubjectId = 12,
                StudentId = 17,
                StudentCardId = "231600348",
                Name = "Sam Lee"
            }
        };
        _subjectRepository.GetPendingRequestsAsync(9, 8, null).Returns(Task.FromResult(requests));

        var (result, returned) = await _enrolledSubject.GetPendingRequestsAsync(9, 8, null);

        Assert.True(result.Succeeded);
        Assert.Same(requests, returned);
        await _subjectRepository.Received(1).GetPendingRequestsAsync(9, 8, null);
    }

    [Fact]
    public async Task GetPendingRequestsAsync_ForwardsStudentCardIdFilter()
    {
        IReadOnlyList<StudentSubjectRequestDto> requests = new List<StudentSubjectRequestDto>
        {
            new()
            {
                EnrollmentId = 4,
                SubjectOwnerId = 8,
                SubjectId = 12,
                StudentId = 17,
                StudentCardId = "231600348",
                Name = "Sam Lee"
            }
        };
        _subjectRepository.GetPendingRequestsAsync(9, null, "2316").Returns(Task.FromResult(requests));

        var (result, returned) = await _enrolledSubject.GetPendingRequestsAsync(9, null, "2316");

        Assert.True(result.Succeeded);
        Assert.Same(requests, returned);
        await _subjectRepository.Received(1).GetPendingRequestsAsync(9, null, "2316");
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(4, 0)]
    public async Task AcceptRequestAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(long enrollmentId, long doctorId)
    {
        var (result, request) = await _enrolledSubject.AcceptRequestAsync(enrollmentId, doctorId);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(request);
        await _subjectRepository.DidNotReceive()
            .AcceptRequestAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task AcceptRequestAsync_ReturnsRequestNotFound_WhenRepositoryReturnsNull()
    {
        _subjectRepository.AcceptRequestAsync(4, 9)
            .Returns(Task.FromResult<StudentSubjectRequestDto?>(null));

        var (result, request) = await _enrolledSubject.AcceptRequestAsync(4, 9);

        Assert.False(result.Succeeded);
        Assert.Equal("RequestNotFound", result.ErrorCode);
        Assert.Null(request);
    }

    [Fact]
    public async Task AcceptRequestAsync_ReturnsRequest_OnSuccess()
    {
        var accepted = new StudentSubjectRequestDto
        {
            EnrollmentId = 4,
            SubjectOwnerId = 8,
            SubjectId = 12,
            StudentId = 17,
            StudentCardId = "231600348",
            Name = "Sam Lee"
        };
        _subjectRepository.AcceptRequestAsync(4, 9)
            .Returns(Task.FromResult<StudentSubjectRequestDto?>(accepted));

        var (result, request) = await _enrolledSubject.AcceptRequestAsync(4, 9);

        Assert.True(result.Succeeded);
        Assert.Same(accepted, request);
        Assert.True(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(4, 0)]
    public async Task RejectRequestAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(long enrollmentId, long doctorId)
    {
        var result = await _enrolledSubject.RejectRequestAsync(enrollmentId, doctorId);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        await _subjectRepository.DidNotReceive()
            .RejectRequestAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task RejectRequestAsync_ReturnsRequestNotFound_WhenRepositoryReturnsFalse()
    {
        _subjectRepository.RejectRequestAsync(4, 9).Returns(Task.FromResult(false));

        var result = await _enrolledSubject.RejectRequestAsync(4, 9);

        Assert.False(result.Succeeded);
        Assert.Equal("RequestNotFound", result.ErrorCode);
    }

    [Fact]
    public async Task RejectRequestAsync_Succeeds_WhenRepositoryReturnsTrue()
    {
        _subjectRepository.RejectRequestAsync(4, 9).Returns(Task.FromResult(true));

        var result = await _enrolledSubject.RejectRequestAsync(4, 9);

        Assert.True(result.Succeeded);
        await _subjectRepository.Received(1).RejectRequestAsync(4, 9);
    }

    [Fact]
    public async Task AcceptAllRequestsAsync_ReturnsInvalidRequest_WhenDoctorIdIsInvalid()
    {
        var (result, acceptedEnrollmentIds) = await _enrolledSubject.AcceptAllRequestsAsync(0);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Empty(acceptedEnrollmentIds);
        await _subjectRepository.DidNotReceive().AcceptAllRequestsAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task AcceptAllRequestsAsync_ReturnsAcceptedEnrollmentIds_OnSuccess()
    {
        var acceptedIds = new List<long> { 1, 2, 3 };
        _subjectRepository.AcceptAllRequestsAsync(9).Returns(Task.FromResult<IReadOnlyList<long>>(acceptedIds));

        var (result, returnedIds) = await _enrolledSubject.AcceptAllRequestsAsync(9);

        Assert.True(result.Succeeded);
        Assert.Equal(3, returnedIds.Count);
        Assert.Equal(acceptedIds, returnedIds);
        await _subjectRepository.Received(1).AcceptAllRequestsAsync(9);
        Assert.True(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Fact]
    public async Task AcceptAllRequestsAsync_DoesNotEnqueueEmail_WhenNoAcceptedIds()
    {
        _subjectRepository.AcceptAllRequestsAsync(9).Returns(Task.FromResult<IReadOnlyList<long>>(Array.Empty<long>()));

        var (result, returnedIds) = await _enrolledSubject.AcceptAllRequestsAsync(9);

        Assert.True(result.Succeeded);
        Assert.Empty(returnedIds);
        Assert.False(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(8, 0)]
    public async Task GetAcceptedStudentsAsync_ReturnsInvalidRequest_WhenIdsAreInvalid(
        long subjectOwnerId,
        long doctorId)
    {
        var (result, students) = await _enrolledSubject.GetAcceptedStudentsAsync(subjectOwnerId, doctorId);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Empty(students);
        await _subjectRepository.DidNotReceive()
            .GetAcceptedStudentsAsync(Arg.Any<long>(), Arg.Any<long>());
    }

    [Fact]
    public async Task GetAcceptedStudentsAsync_ReturnsStudents_ForManagedSubject()
    {
        IReadOnlyList<AcceptedStudentResponseDTO> students = new List<AcceptedStudentResponseDTO>
        {
            new() { StudentId = 17, StudentCardId = "231600348", Name = "Sam Lee" }
        };
        _subjectRepository.GetAcceptedStudentsAsync(8, 9).Returns(Task.FromResult(students));

        var (result, returned) = await _enrolledSubject.GetAcceptedStudentsAsync(8, 9);

        Assert.True(result.Succeeded);
        Assert.Same(students, returned);
        await _subjectRepository.Received(1).GetAcceptedStudentsAsync(8, 9);
    }

    [Fact]
    public async Task GetAllAcceptedStudentsAsync_ReturnsInvalidRequest_WhenDoctorIdIsInvalid()
    {
        var (result, students) = await _enrolledSubject.GetAllAcceptedStudentsAsync(0);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Empty(students);
        await _subjectRepository.DidNotReceive().GetAllAcceptedStudentsAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetAllAcceptedStudentsAsync_ReturnsStudents_ForValidDoctor()
    {
        IReadOnlyList<AcceptedStudentResponseDTO> students = new List<AcceptedStudentResponseDTO>
        {
            new() { StudentId = 17, StudentCardId = "231600348", Name = "Sam Lee" },
            new() { StudentId = 18, StudentCardId = "231600349", Name = "Nora Ali" }
        };
        _subjectRepository.GetAllAcceptedStudentsAsync(9).Returns(Task.FromResult(students));

        var (result, returned) = await _enrolledSubject.GetAllAcceptedStudentsAsync(9);

        Assert.True(result.Succeeded);
        Assert.Same(students, returned);
        Assert.Equal(2, returned.Count);
        await _subjectRepository.Received(1).GetAllAcceptedStudentsAsync(9);
    }

    [Fact]
    public async Task GetSubjectsWithAssignmentCountByDoctorIdAsync_ReturnsSubjectsWithCountsForDoctor()
    {
        IReadOnlyList<SubjectWithAssignmentCount> subjects = new List<SubjectWithAssignmentCount>
        {
            new() { EnrolledSubjectId = 12, SubjectName = "Embedded Systems", AssignmentCount = 3 },
            new() { EnrolledSubjectId = 13, SubjectName = "Digital Logic", AssignmentCount = 0 }
        };
        _subjectRepository.GetSubjectsWithAssignmentCountByDoctorIdAsync(9).Returns(Task.FromResult(subjects));

        var result = await _enrolledSubject.GetSubjectsWithAssignmentCountByDoctorIdAsync(9);

        Assert.Same(subjects, result);
        Assert.Equal(2, result.Count);
        Assert.Equal(12, result[0].EnrolledSubjectId);
        Assert.Equal("Embedded Systems", result[0].SubjectName);
        Assert.Equal(3, result[0].AssignmentCount);
        Assert.Equal(13, result[1].EnrolledSubjectId);
        Assert.Equal("Digital Logic", result[1].SubjectName);
        Assert.Equal(0, result[1].AssignmentCount);
        await _subjectRepository.Received(1).GetSubjectsWithAssignmentCountByDoctorIdAsync(9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetSubjectsWithAssignmentCountByDoctorIdAsync_ReturnsEmpty_WhenDoctorIdIsInvalid(long doctorId)
    {
        var result = await _enrolledSubject.GetSubjectsWithAssignmentCountByDoctorIdAsync(doctorId);

        Assert.Empty(result);
        await _subjectRepository.DidNotReceive().GetSubjectsWithAssignmentCountByDoctorIdAsync(Arg.Any<long>());
    }

    [Fact]
    public async Task GetSubjectsWithAssignmentCountByDoctorIdAsync_ReturnsEmpty_WhenRepositoryReturnsEmpty()
    {
        _subjectRepository.GetSubjectsWithAssignmentCountByDoctorIdAsync(9)
            .Returns(Task.FromResult<IReadOnlyList<SubjectWithAssignmentCount>>(new List<SubjectWithAssignmentCount>()));

        var result = await _enrolledSubject.GetSubjectsWithAssignmentCountByDoctorIdAsync(9);

        Assert.NotNull(result);
        Assert.Empty(result);
        await _subjectRepository.Received(1).GetSubjectsWithAssignmentCountByDoctorIdAsync(9);
    }

    [Fact]
    public async Task GetSubjectsWithAssignmentCountByDoctorIdAsync_PreservesSubjectWithZeroAssignments()
    {
        IReadOnlyList<SubjectWithAssignmentCount> subjects = new List<SubjectWithAssignmentCount>
        {
            new() { EnrolledSubjectId = 12, SubjectName = "Embedded Systems", AssignmentCount = 0 }
        };
        _subjectRepository.GetSubjectsWithAssignmentCountByDoctorIdAsync(9).Returns(Task.FromResult(subjects));

        var result = await _enrolledSubject.GetSubjectsWithAssignmentCountByDoctorIdAsync(9);

        var subject = Assert.Single(result);
        Assert.Equal(12, subject.EnrolledSubjectId);
        Assert.Equal("Embedded Systems", subject.SubjectName);
        Assert.Equal(0, subject.AssignmentCount);
        await _subjectRepository.Received(1).GetSubjectsWithAssignmentCountByDoctorIdAsync(9);
    }

    [Fact]
    public async Task GetEnrolledSubjectsForStudentAsync_ReturnsInvalidRequest_WhenStudentIdIsInvalid()
    {
        var (result, subjects) = await _enrolledSubject.GetEnrolledSubjectsForStudentAsync(0, null, null, null);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Empty(subjects);
        await _subjectRepository.DidNotReceive()
            .GetEnrolledSubjectsForStudentAsync(Arg.Any<long>(), Arg.Any<string>(), Arg.Any<long[]>(), Arg.Any<string>());
    }

    [Fact]
    public async Task GetEnrolledSubjectsForStudentAsync_ReturnsSubjects_ForValidStudent()
    {
        var subjects = new List<StudentEnrolledSubjectResponseDTO>
        {
            new() { EnrolledSubjectId = 5, SubjectName = "Math 101", DoctorNames = new() { "Dr. Smith" }, TaNames = new() { "TA Jones" }, Status = "not joined yet" },
            new() { EnrolledSubjectId = 6, SubjectName = "Physics 101", DoctorNames = new() { "Dr. Brown" }, TaNames = new List<string>(), Status = "requested" },
            new() { EnrolledSubjectId = 7, SubjectName = "Chemistry 101", DoctorNames = new() { "Dr. White" }, TaNames = new() { "TA Green" }, Status = "joined" }
        };
        _subjectRepository.GetEnrolledSubjectsForStudentAsync(17, "Math", Arg.Is<long[]>(x => x.Length == 1 && x[0] == 1), "not-joined-yet")
            .Returns(Task.FromResult<IReadOnlyList<StudentEnrolledSubjectResponseDTO>>(subjects));

        var (result, returned) = await _enrolledSubject.GetEnrolledSubjectsForStudentAsync(17, "Math", new long[] { 1 }, "not-joined-yet");

        Assert.True(result.Succeeded);
        Assert.Equal(3, returned.Count);
        Assert.Equal("Math 101", returned[0].SubjectName);
        Assert.Equal("not joined yet", returned[0].Status);
        Assert.Equal("requested", returned[1].Status);
        Assert.Equal("joined", returned[2].Status);
        await _subjectRepository.Received(1).GetEnrolledSubjectsForStudentAsync(17, "Math", Arg.Is<long[]>(x => x.Length == 1 && x[0] == 1), "not-joined-yet");
    }

    [Fact]
    public async Task GetEnrolledSubjectsForStudentAsync_ForwardsAllFilters()
    {
        var subjects = new List<StudentEnrolledSubjectResponseDTO>
        {
            new() { EnrolledSubjectId = 5, SubjectName = "Math 101", DoctorNames = new() { "Dr. Smith" }, TaNames = new() { "TA Jones" }, Status = "joined" }
        };
        _subjectRepository.GetEnrolledSubjectsForStudentAsync(17, "Math", Arg.Is<long[]>(x => x.Length == 2 && x[0] == 1 && x[1] == 2), "joined")
            .Returns(Task.FromResult<IReadOnlyList<StudentEnrolledSubjectResponseDTO>>(subjects));

        var (result, returned) = await _enrolledSubject.GetEnrolledSubjectsForStudentAsync(17, "Math", new long[] { 1, 2 }, "joined");

        Assert.True(result.Succeeded);
        Assert.Equal(subjects.Count, returned.Count);
        Assert.Equal(subjects[0].EnrolledSubjectId, returned[0].EnrolledSubjectId);
        Assert.Equal(subjects[0].SubjectName, returned[0].SubjectName);
        Assert.Equal(subjects[0].Status, returned[0].Status);
        await _subjectRepository.Received(1).GetEnrolledSubjectsForStudentAsync(17, "Math", Arg.Is<long[]>(x => x.Length == 2 && x[0] == 1 && x[1] == 2), "joined");
    }

    // ---------- BulkAcceptRequestsAsync ----------

    [Fact]
    public async Task BulkAcceptRequestsAsync_ReturnsInvalidRequest_WhenDoctorIdIsInvalid()
    {
        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(0, 8, new[] { "A123" });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(response);
        await _subjectRepository.DidNotReceive()
            .AcceptRequestsByCardIdsAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<string>>());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_ReturnsInvalidRequest_WhenSubjectOwnerIdIsInvalid()
    {
        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, 0, new[] { "A123" });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(response);
        await _subjectRepository.DidNotReceive()
            .AcceptRequestsByCardIdsAsync(Arg.Any<long>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<string>>());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_ReturnsRequestNotFound_WhenSubjectNotManageable()
    {
        _subjectRepository.AcceptRequestsByCardIdsAsync(8, 9, Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(null));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, 8, new[] { "A123" });

        Assert.False(result.Succeeded);
        Assert.Equal("RequestNotFound", result.ErrorCode);
        Assert.Null(response);
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_ReturnsResults_WithAcceptedAndSkipped()
    {
        var repoResult = new BulkAcceptResultDTO
        {
            AcceptedCount = 2,
            SkippedCount = 1,
            Results = new List<BulkAcceptResultItemDTO>
            {
                new() { StudentCardId = "A123", EnrollmentId = 1, Status = "Accepted" },
                new() { StudentCardId = "B456", EnrollmentId = 2, Status = "Accepted" },
                new() { StudentCardId = "C789", EnrollmentId = null, Status = "NoPendingRequest" }
            }
        };
        _subjectRepository.AcceptRequestsByCardIdsAsync(8, 9, Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(repoResult));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, 8, new[] { "A123", "B456", "C789" });

        Assert.True(result.Succeeded);
        Assert.NotNull(response);
        Assert.Equal(2, response!.AcceptedCount);
        Assert.Equal(1, response.SkippedCount);
        Assert.Equal(3, response.Results.Count);
        await _subjectRepository.Received(1).AcceptRequestsByCardIdsAsync(
            8, 9, Arg.Is<IReadOnlyList<string>>(list => list.Count == 3));
        Assert.True(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_TrimsAndDeduplicatesCardIds()
    {
        _subjectRepository.AcceptRequestsByCardIdsAsync(8, 9, Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(new BulkAcceptResultDTO
            {
                AcceptedCount = 1,
                SkippedCount = 0,
                Results = new List<BulkAcceptResultItemDTO>
                {
                    new() { StudentCardId = "A123", EnrollmentId = 1, Status = "Accepted" }
                }
            }));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(
            9, 8, new[] { "  A123 ", "a123", "B456", "B456", "  " });

        Assert.True(result.Succeeded);
        await _subjectRepository.Received(1).AcceptRequestsByCardIdsAsync(
            8, 9, Arg.Is<IReadOnlyList<string>>(list => list.Count == 2));
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_EmptyCardIdsList_AcceptsAllPending()
    {
        var repoResult = new BulkAcceptResultDTO
        {
            AcceptedCount = 3,
            SkippedCount = 0,
            Results = new List<BulkAcceptResultItemDTO>
            {
                new() { StudentCardId = "A123", EnrollmentId = 1, Status = "Accepted" },
                new() { StudentCardId = "B456", EnrollmentId = 2, Status = "Accepted" },
                new() { StudentCardId = "C789", EnrollmentId = 3, Status = "Accepted" }
            }
        };
        _subjectRepository.AcceptRequestsByCardIdsAsync(8, 9, Arg.Is<IReadOnlyList<string>>(list => list.Count == 0))
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(repoResult));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, 8, new List<string>());

        Assert.True(result.Succeeded);
        Assert.Equal(3, response!.AcceptedCount);
        Assert.True(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_DoesNotEnqueueEmail_WhenNoAccepted()
    {
        var repoResult = new BulkAcceptResultDTO
        {
            AcceptedCount = 0,
            SkippedCount = 2,
            Results = new List<BulkAcceptResultItemDTO>
            {
                new() { StudentCardId = "C789", EnrollmentId = null, Status = "NoPendingRequest" },
                new() { StudentCardId = "D012", EnrollmentId = 99, Status = "AlreadyAccepted" }
            }
        };
        _subjectRepository.AcceptRequestsByCardIdsAsync(8, 9, Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(repoResult));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, 8, new[] { "C789", "D012" });

        Assert.True(result.Succeeded);
        Assert.Equal(0, response!.AcceptedCount);
        Assert.False(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_ReturnsInvalidRequest_WhenSubjectOwnerIdIsNegative()
    {
        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, -1, new[] { "A123" });

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidRequest", result.ErrorCode);
        Assert.Null(response);
        await _subjectRepository.DidNotReceive()
            .AcceptRequestsByCardIdsAsync(Arg.Any<long?>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<string>>());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_AcceptsAllManagedSubjects_WhenSubjectOwnerIdIsNull()
    {
        var repoResult = new BulkAcceptResultDTO
        {
            AcceptedCount = 2,
            SkippedCount = 0,
            Results = new List<BulkAcceptResultItemDTO>
            {
                new() { StudentCardId = "A123", EnrollmentId = 1, Status = "Accepted" },
                new() { StudentCardId = "A123", EnrollmentId = 7, Status = "Accepted" }
            }
        };
        _subjectRepository.AcceptRequestsByCardIdsAsync(
                null, 9, Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(repoResult));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(9, null, new[] { "A123" });

        Assert.True(result.Succeeded);
        Assert.NotNull(response);
        Assert.Equal(2, response!.AcceptedCount);
        Assert.Equal(2, response.Results.Count);
        await _subjectRepository.Received(1).AcceptRequestsByCardIdsAsync(
            null, 9, Arg.Is<IReadOnlyList<string>>(list => list.Count == 1));
        Assert.True(_backgroundJobClient.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
            .Any());
    }

    [Fact]
    public async Task BulkAcceptRequestsAsync_PreservesOneResultPerEnrollment_ForMultiSubjectMatches()
    {
        var repoResult = new BulkAcceptResultDTO
        {
            AcceptedCount = 1,
            SkippedCount = 1,
            Results = new List<BulkAcceptResultItemDTO>
            {
                new() { StudentCardId = "A123", EnrollmentId = 1, Status = "Accepted" },
                new() { StudentCardId = "A123", EnrollmentId = 5, Status = "AlreadyAccepted" },
                new() { StudentCardId = "B456", EnrollmentId = null, Status = "NoPendingRequest" }
            }
        };
        _subjectRepository.AcceptRequestsByCardIdsAsync(
                Arg.Any<long?>(), Arg.Any<long>(), Arg.Any<IReadOnlyList<string>>())
            .Returns(Task.FromResult<BulkAcceptResultDTO?>(repoResult));

        var (result, response) = await _enrolledSubject.BulkAcceptRequestsAsync(
            9, null, new[] { "A123", "B456" });

        Assert.True(result.Succeeded);
        Assert.NotNull(response);
        Assert.Equal(3, response!.Results.Count);
        Assert.Equal("Accepted", response.Results[0].Status);
        Assert.Equal("AlreadyAccepted", response.Results[1].Status);
        Assert.Equal("NoPendingRequest", response.Results[2].Status);
    }
}
