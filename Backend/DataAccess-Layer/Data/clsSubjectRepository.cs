using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsSubjectRepository : ISubjectRepository
{
    private readonly ApplicationDbContext _context;

    public clsSubjectRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<SubjectResponseDTO?> GetByIdAsync(long id) =>
        _context.Subjects
            .Where(x => x.Id == id && !x.IsDeleted)
            .Select(ProjectToDto())
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<SubjectResponseDTO>> GetAllAsync() =>
        await _context.Subjects
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(ProjectToDto())
            .ToListAsync();

    public async Task<IReadOnlyList<SubjectResponseDTO>> GetDoctorSubjectsAsync(
        string? name,
        long? departmentId)
    {
        var query = _context.Subjects.Where(x => !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(name))
        {
            var searchName = name.Trim();
            query = query.Where(x => x.Name.Contains(searchName));
        }

        if (departmentId.HasValue)
        {
            query = query.Where(x => x.SubjectDepartments
                .Any(subjectDepartment => subjectDepartment.DepartmentId == departmentId.Value));
        }

        return await query
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(ProjectToDto())
            .ToListAsync();
    }

    public async Task<bool> TryTakeAsync(long subjectId, long doctorId)
    {
        try
        {
            var insertedRows = await _context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [EnrolledSubjects] ([SubjectId], [DoctorId])
                SELECT [s].[Id], {doctorId}
                FROM [Subjects] AS [s]
                WHERE [s].[Id] = {subjectId}
                    AND [s].[IsDeleted] = CAST(0 AS bit)
                    AND [s].[IsOpen] = CAST(1 AS bit)
                    AND NOT EXISTS (
                        SELECT 1
                        FROM [EnrolledSubjects] AS [owner]
                        WHERE [owner].[SubjectId] = [s].[Id]
                    );
                """);

            return insertedRows == 1;
        }
        catch (SqlException exception) when (IsSubjectAlreadyOwned(exception))
        {
            return false;
        }
    }

    public async Task<bool> CanManageSubjectMembersAsync(long subjectId, long doctorId) =>
        await CanManageAsync(subjectId, doctorId);

    public async Task<IReadOnlyList<SubjectDoctorCandidateDTO>> SearchDoctorCandidatesAsync(string name)
    {
        var searchName = name.Trim();
        return await _context.Doctors
            .Where(x => !x.IsDeleted && x.User!.UserName!.Contains(searchName))
            .OrderBy(x => x.User!.UserName)
            .Select(x => new SubjectDoctorCandidateDTO
            {
                DoctorId = x.Id,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .ToListAsync();
    }

    public Task<SubjectDoctorCandidateDTO?> GetDoctorCandidateAsync(long doctorId) =>
        _context.Doctors
            .Where(x => x.Id == doctorId && !x.IsDeleted)
            .Select(x => new SubjectDoctorCandidateDTO
            {
                DoctorId = x.Id,
                Name = x.User!.UserName!,
                Email = x.User!.Email!
            })
            .FirstOrDefaultAsync();

    public async Task<SubjectDoctorMemberResponseDTO?> AddDoctorMemberAsync(
        long subjectId,
        long doctorId,
        SubjectDoctorRole role)
    {
        var candidate = await GetDoctorCandidateAsync(doctorId);
        if (candidate is null)
        {
            return null;
        }

        var enrolledSubjectId = await _context.EnrolledSubjects
            .Where(x => x.SubjectId == subjectId && !x.Subject!.IsDeleted)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync();

        if (enrolledSubjectId is null)
        {
            return null;
        }

        var member = new SubjectDoctorMember
        {
            EnrolledSubjectId = enrolledSubjectId.Value,
            DoctorId = doctorId,
            Role = role
        };

        _context.SubjectDoctorMembers.Add(member);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            _context.Entry(member).State = EntityState.Detached;
            return null;
        }

        return new SubjectDoctorMemberResponseDTO
        {
            Id = member.Id,
            EnrolledSubjectId = member.EnrolledSubjectId,
            DoctorId = member.DoctorId,
            Name = candidate.Name,
            Email = candidate.Email,
            Role = member.Role
        };
    }

    public async Task<bool> RemoveDoctorMemberAsync(long subjectId, long doctorId)
    {
        if (await _context.EnrolledSubjects
                .AnyAsync(x => x.SubjectId == subjectId && x.DoctorId == doctorId))
        {
            return false;
        }

        var enrolledSubjectId = await _context.EnrolledSubjects
            .Where(x => x.SubjectId == subjectId && !x.Subject!.IsDeleted)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync();

        var member = await _context.SubjectDoctorMembers
            .FirstOrDefaultAsync(x => x.EnrolledSubjectId == enrolledSubjectId && x.DoctorId == doctorId);

        if (member is null)
        {
            return false;
        }

        _context.SubjectDoctorMembers.Remove(member);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<IReadOnlyList<SubjectLeaderCandidateDTO>> SearchLeaderCandidatesAsync(string search)
    {
        var searchTerm = search.Trim();
        return await _context.Students
            .Where(x => x.User!.UserName!.Contains(searchTerm) || x.StudentCardId.Contains(searchTerm))
            .OrderBy(x => x.User!.UserName)
            .Select(x => new SubjectLeaderCandidateDTO
            {
                StudentCardId = x.StudentCardId,
                Name = x.User!.UserName!
            })
            .ToListAsync();
    }

    public Task<SubjectLeaderCandidateDTO?> GetLeaderCandidateByCardIdAsync(string studentCardId) =>
        _context.Students
            .Where(x => x.StudentCardId == studentCardId)
            .Select(x => new SubjectLeaderCandidateDTO
            {
                StudentCardId = x.StudentCardId,
                Name = x.User!.UserName!
            })
            .FirstOrDefaultAsync();

    public async Task<SubjectLeaderResponseDTO?> AddLeaderAsync(
        long subjectId,
        string studentCardId,
        long doctorAcceptedId)
    {
        var ownerId = await _context.EnrolledSubjects
            .Where(x => x.SubjectId == subjectId && !x.Subject!.IsDeleted)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync();
        var candidate = await GetLeaderCandidateByCardIdAsync(studentCardId);

        if (!ownerId.HasValue || candidate is null)
        {
            return null;
        }

        var studentId = await _context.Students
            .Where(x => x.StudentCardId == studentCardId)
            .Select(x => x.Id)
            .FirstAsync();

        if (await _context.SubjectLeaders
                .AnyAsync(x => x.EnrolledSubjectId == ownerId.Value && x.StudentId == studentId))
        {
            return null;
        }

        var leader = new SubjectLeader
        {
            EnrolledSubjectId = ownerId.Value,
            StudentId = studentId
        };
        var enrollment = await _context.StudentSubjectEnrollments
            .FirstOrDefaultAsync(x => x.SubjectOwnerId == ownerId.Value && x.StudentId == studentId);
        var isNewEnrollment = enrollment is null;
        var existingEnrollmentWasAccepted = enrollment?.IsAccepted == true;

        if (enrollment is null)
        {
            enrollment = new StudentSubjectEnrollment
            {
                SubjectOwnerId = ownerId.Value,
                StudentId = studentId,
                IsAccepted = true,
                DoctorAcceptedId = doctorAcceptedId
            };
        }
        else if (!existingEnrollmentWasAccepted)
        {
            enrollment.IsAccepted = true;
            enrollment.DoctorAcceptedId = doctorAcceptedId;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        _context.SubjectLeaders.Add(leader);
        if (isNewEnrollment)
        {
            _context.StudentSubjectEnrollments.Add(enrollment);
        }

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            await transaction.RollbackAsync();
            _context.Entry(leader).State = EntityState.Detached;
            if (isNewEnrollment || !existingEnrollmentWasAccepted)
            {
                _context.Entry(enrollment).State = EntityState.Detached;
            }
            return null;
        }

        return new SubjectLeaderResponseDTO
        {
            Id = leader.Id,
            EnrolledSubjectId = leader.EnrolledSubjectId,
            StudentId = leader.StudentId,
            StudentCardId = candidate.StudentCardId,
            Name = candidate.Name,
            EnrollmentId = enrollment.Id,
            IsAccepted = enrollment.IsAccepted,
            DoctorAcceptedId = enrollment.DoctorAcceptedId ?? doctorAcceptedId
        };
    }

    public async Task<bool> RemoveLeaderAsync(long subjectId, string studentCardId)
    {
        var enrolledSubjectId = await _context.EnrolledSubjects
            .Where(x => x.SubjectId == subjectId && !x.Subject!.IsDeleted)
            .Select(x => (long?)x.Id)
            .FirstOrDefaultAsync();

        var leader = await _context.SubjectLeaders
            .FirstOrDefaultAsync(x => x.EnrolledSubjectId == enrolledSubjectId &&
                                      x.Student!.StudentCardId == studentCardId);

        if (leader is null)
        {
            return false;
        }

        _context.SubjectLeaders.Remove(leader);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<SubjectMembersResponseDTO?> GetMembersByOwnerIdAsync(long subjectOwnerId)
    {
        var owner = await _context.EnrolledSubjects
            .Where(x => x.Id == subjectOwnerId && !x.Subject!.IsDeleted && !x.Doctor!.IsDeleted)
            .Select(x => new
            {
                x.SubjectId,
                Doctor = new SubjectDoctorCandidateDTO
                {
                    DoctorId = x.DoctorId,
                    Name = x.Doctor!.User!.UserName!,
                    Email = x.Doctor.User!.Email!
                }
            })
            .FirstOrDefaultAsync();

        if (owner is null)
        {
            return null;
        }

        var doctors = await _context.SubjectDoctorMembers
            .Where(x => x.EnrolledSubjectId == subjectOwnerId &&
                        x.Role == SubjectDoctorRole.Doctor &&
                        !x.Doctor!.IsDeleted)
            .OrderBy(x => x.Doctor!.User!.UserName)
            .Select(x => new SubjectDoctorCandidateDTO
            {
                DoctorId = x.DoctorId,
                Name = x.Doctor!.User!.UserName!,
                Email = x.Doctor.User!.Email!
            })
            .ToListAsync();

        var tas = await _context.SubjectDoctorMembers
            .Where(x => x.EnrolledSubjectId == subjectOwnerId &&
                        x.Role == SubjectDoctorRole.TA &&
                        !x.Doctor!.IsDeleted)
            .OrderBy(x => x.Doctor!.User!.UserName)
            .Select(x => new SubjectDoctorCandidateDTO
            {
                DoctorId = x.DoctorId,
                Name = x.Doctor!.User!.UserName!,
                Email = x.Doctor.User!.Email!
            })
            .ToListAsync();

        var leaders = await _context.SubjectLeaders
            .Where(x => x.EnrolledSubjectId == subjectOwnerId)
            .OrderBy(x => x.Student!.User!.UserName)
            .Select(x => new SubjectLeaderCandidateDTO
            {
                StudentCardId = x.Student!.StudentCardId,
                Name = x.Student.User!.UserName!
            })
            .ToListAsync();

        return new SubjectMembersResponseDTO
        {
            Doctors = new[] { owner.Doctor }
                .Concat(doctors)
                .GroupBy(x => x.DoctorId)
                .Select(group => new SubjectMemberDoctorDTO
                {
                    DoctorId = group.Key,
                    IsOwner = group.Key == owner.Doctor.DoctorId,
                    Name = group.First().Name,
                    Email = group.First().Email
                })
                .OrderBy(x => x.Name)
                .ToList(),
            Tas = tas
                .Select(x => new SubjectMemberDoctorDTO
                {
                    DoctorId = x.DoctorId,
                    Name = x.Name,
                    Email = x.Email
                })
                .ToList(),
            Leaders = leaders
        };
    }

    public async Task<IReadOnlyList<DoctorEnrolledSubjectResponseDTO>> GetEnrolledSubjectsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return Array.Empty<DoctorEnrolledSubjectResponseDTO>();
        }

        var owners = await _context.EnrolledSubjects
            .Where(x => !x.Subject!.IsDeleted &&
                        !x.Doctor!.IsDeleted &&
                        (x.DoctorId == doctorId ||
                         _context.SubjectDoctorMembers.Any(member =>
                             member.EnrolledSubjectId == x.Id && member.DoctorId == doctorId)))
            .OrderBy(x => x.SubjectId)
            .Select(x => new
            {
                x.Id,
                x.SubjectId,
                Name = x.Subject!.Name,
                DepartmentNames = x.Subject!.SubjectDepartments
                    .OrderBy(subjectDepartment => subjectDepartment.DepartmentId)
                    .Select(subjectDepartment => subjectDepartment.Department!.Name)
                    .ToList(),
                Owner = new SubjectDoctorCandidateDTO
                {
                    DoctorId = x.DoctorId,
                    Name = x.Doctor!.User!.UserName!,
                    Email = x.Doctor.User!.Email!
                }
            })
            .ToListAsync();

        if (owners.Count == 0)
        {
            return Array.Empty<DoctorEnrolledSubjectResponseDTO>();
        }

        var ownerIds = owners.Select(x => x.Id).ToArray();

        var doctorMembers = await _context.SubjectDoctorMembers
            .Where(x => ownerIds.Contains(x.EnrolledSubjectId) &&
                        x.Role == SubjectDoctorRole.Doctor &&
                        !x.Doctor!.IsDeleted)
            .Select(x => new
            {
                x.EnrolledSubjectId,
                Member = new SubjectDoctorCandidateDTO
                {
                    DoctorId = x.DoctorId,
                    Name = x.Doctor!.User!.UserName!,
                    Email = x.Doctor.User!.Email!
                }
            })
            .ToListAsync();
        var tas = await _context.SubjectDoctorMembers
            .Where(x => ownerIds.Contains(x.EnrolledSubjectId) &&
                        x.Role == SubjectDoctorRole.TA &&
                        !x.Doctor!.IsDeleted)
            .Select(x => new
            {
                x.EnrolledSubjectId,
                Member = new SubjectDoctorCandidateDTO
                {
                    DoctorId = x.DoctorId,
                    Name = x.Doctor!.User!.UserName!,
                    Email = x.Doctor.User!.Email!
                }
            })
            .ToListAsync();
        var leaders = await _context.SubjectLeaders
            .Where(x => ownerIds.Contains(x.EnrolledSubjectId))
            .Select(x => new
            {
                x.EnrolledSubjectId,
                Member = new SubjectLeaderCandidateDTO
                {
                    StudentCardId = x.Student!.StudentCardId,
                    Name = x.Student.User!.UserName!
                }
            })
            .ToListAsync();
        var acceptedCounts = await _context.StudentSubjectEnrollments
            .Where(x => ownerIds.Contains(x.SubjectOwnerId) && x.IsAccepted)
            .GroupBy(x => x.SubjectOwnerId)
            .Select(g => new { SubjectOwnerId = g.Key, Count = g.Count() })
            .ToListAsync();

        var doctorLookup = doctorMembers.ToLookup(x => x.EnrolledSubjectId, x => x.Member);
        var taLookup = tas.ToLookup(x => x.EnrolledSubjectId, x => x.Member);
        var leaderLookup = leaders.ToLookup(x => x.EnrolledSubjectId, x => x.Member);
        var countLookup = acceptedCounts.ToDictionary(x => x.SubjectOwnerId, x => x.Count);

        return owners.Select(owner =>
        {
            var doctors = new[] { owner.Owner }
                .Concat(doctorLookup[owner.Id])
                .GroupBy(x => x.DoctorId)
                .Select(group => group.First())
                .OrderBy(x => x.Name)
                .Select(x => new SubjectMemberDoctorDTO
                {
                    DoctorId = x.DoctorId,
                    IsOwner = x.DoctorId == owner.Owner.DoctorId,
                    Name = x.Name,
                    Email = x.Email
                })
                .ToList();

            return new DoctorEnrolledSubjectResponseDTO
            {
                SubjectId = owner.SubjectId,
                Name = owner.Name,
                DepartmentNames = owner.DepartmentNames,
                SubjectOwnerId = owner.Id,
                Doctors = doctors,
                Tas = taLookup[owner.Id]
                    .OrderBy(x => x.Name)
                    .Select(x => new SubjectMemberDoctorDTO
                    {
                        DoctorId = x.DoctorId,
                        Name = x.Name,
                        Email = x.Email
                    })
                    .ToList(),
                Leaders = leaderLookup[owner.Id]
                    .OrderBy(x => x.Name)
                    .ToList(),
                AcceptedStudentsCount = countLookup.TryGetValue(owner.Id, out var count) ? count : 0
            };
        }).ToList();
    }

    public async Task<IReadOnlyList<SubjectWithAssignmentCount>> GetSubjectsWithAssignmentCountByDoctorIdAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return Array.Empty<SubjectWithAssignmentCount>();
        }

        var owners = await _context.EnrolledSubjects
            .Where(x => !x.Subject!.IsDeleted &&
                        !x.Doctor!.IsDeleted &&
                        (x.DoctorId == doctorId ||
                         _context.SubjectDoctorMembers.Any(member =>
                             member.EnrolledSubjectId == x.Id && member.DoctorId == doctorId)))
            .OrderBy(x => x.SubjectId)
            .Select(x => new
            {
                x.Id,
                x.SubjectId,
                SubjectName = x.Subject!.Name
            })
            .ToListAsync();

        if (owners.Count == 0)
        {
            return Array.Empty<SubjectWithAssignmentCount>();
        }

        var ownerIds = owners.Select(x => x.Id).ToArray();

        var assignmentCounts = await _context.Assignments
            .Where(a => ownerIds.Contains(a.SubjectOwnerId))
            .GroupBy(a => a.SubjectOwnerId)
            .Select(g => new { SubjectOwnerId = g.Key, Count = g.Count() })
            .ToListAsync();

        var countLookup = assignmentCounts.ToDictionary(x => x.SubjectOwnerId, x => x.Count);

        return owners.Select(owner => new SubjectWithAssignmentCount
        {
            EnrolledSubjectId = owner.Id,
            SubjectName = owner.SubjectName,
            AssignmentCount = countLookup.TryGetValue(owner.Id, out var count) ? count : 0
        }).ToList();
    }

    public async Task<StudentSubjectRequestDto?> RequestToJoinAsync(long subjectOwnerId, long studentId)
    {
        if (subjectOwnerId <= 0 || studentId <= 0)
        {
            return null;
        }

        var owner = await _context.EnrolledSubjects
            .Where(x => x.Id == subjectOwnerId && !x.Subject!.IsDeleted)
            .Select(x => new { x.Id, x.SubjectId })
            .FirstOrDefaultAsync();

        if (owner is null)
        {
            return null;
        }

        var alreadyEnrolled = await _context.StudentSubjectEnrollments
            .AnyAsync(x => x.SubjectOwnerId == subjectOwnerId && x.StudentId == studentId);
        if (alreadyEnrolled)
        {
            return null;
        }

        var enrollment = new StudentSubjectEnrollment
        {
            SubjectOwnerId = subjectOwnerId,
            StudentId = studentId,
            IsAccepted = false
        };

        _context.StudentSubjectEnrollments.Add(enrollment);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            _context.Entry(enrollment).State = EntityState.Detached;
            return null;
        }

        return new StudentSubjectRequestDto
        {
            EnrollmentId = enrollment.Id,
            SubjectOwnerId = subjectOwnerId,
            SubjectId = owner.SubjectId,
            StudentId = studentId,
            StudentCardId = string.Empty,
            Name = string.Empty
        };
    }

    public async Task<IReadOnlyList<StudentSubjectRequestDto>> GetPendingRequestsAsync(
        long doctorId,
        long? subjectOwnerId,
        string? studentCardId)
    {
        if (doctorId <= 0)
        {
            return Array.Empty<StudentSubjectRequestDto>();
        }

        var managedSubjectIds = await ManagedSubjectIdsAsync(doctorId);
        if (managedSubjectIds.Count == 0)
        {
            return Array.Empty<StudentSubjectRequestDto>();
        }

        var query = _context.StudentSubjectEnrollments
            .Where(x => !x.IsAccepted &&
                        managedSubjectIds.Contains(x.EnrolledSubject!.SubjectId));

        if (subjectOwnerId.HasValue)
        {
            query = query.Where(x => x.SubjectOwnerId == subjectOwnerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(studentCardId))
        {
            var searchCardId = studentCardId.Trim().ToLowerInvariant();
            query = query.Where(x => x.Student!.StudentCardId.ToLower().Contains(searchCardId));
        }

        return await query
            .OrderBy(x => x.Id)
            .Select(x => new StudentSubjectRequestDto
            {
                EnrollmentId = x.Id,
                SubjectOwnerId = x.SubjectOwnerId,
                SubjectId = x.EnrolledSubject!.SubjectId,
                StudentId = x.StudentId,
                StudentCardId = x.Student!.StudentCardId,
                Name = x.Student.User!.UserName!
            })
            .ToListAsync();
    }

    public async Task<StudentSubjectRequestDto?> AcceptRequestAsync(long enrollmentId, long doctorId)
    {
        if (enrollmentId <= 0 || doctorId <= 0)
        {
            return null;
        }

        var enrollment = await _context.StudentSubjectEnrollments
            .Include(x => x.EnrolledSubject)
            .Include(x => x.Student).ThenInclude(x=>x.User)
            .FirstOrDefaultAsync(x => x.Id == enrollmentId);

        if (enrollment is null || enrollment.IsAccepted)
        {
            return null;
        }

        if (!await CanManageAsync(enrollment.EnrolledSubject!.SubjectId, doctorId))
        {
            return null;
        }

        enrollment.IsAccepted = true;
        enrollment.DoctorAcceptedId = doctorId;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return null;
        }

        return new StudentSubjectRequestDto
        {
            EnrollmentId = enrollment.Id,
            SubjectOwnerId = enrollment.SubjectOwnerId,
            SubjectId = enrollment.EnrolledSubject.SubjectId,
            StudentId = enrollment.StudentId,
            StudentCardId = enrollment.Student!.StudentCardId,
            Name = enrollment.Student.User!.UserName!
        };
    }

    public async Task<bool> RejectRequestAsync(long enrollmentId, long doctorId)
    {
        if (enrollmentId <= 0 || doctorId <= 0)
        {
            return false;
        }

        var enrollment = await _context.StudentSubjectEnrollments
            .Include(x => x.EnrolledSubject)
            .FirstOrDefaultAsync(x => x.Id == enrollmentId);

        if (enrollment is null || enrollment.IsAccepted)
        {
            return false;
        }

        if (!await CanManageAsync(enrollment.EnrolledSubject!.SubjectId, doctorId))
        {
            return false;
        }

        _context.StudentSubjectEnrollments.Remove(enrollment);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<IReadOnlyList<long>> AcceptAllRequestsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return Array.Empty<long>();
        }

        var managedSubjectIds = await ManagedSubjectIdsAsync(doctorId);
        if (managedSubjectIds.Count == 0)
        {
            return Array.Empty<long>();
        }

        var pending = await _context.StudentSubjectEnrollments
            .Where(x => !x.IsAccepted && managedSubjectIds.Contains(x.EnrolledSubject!.SubjectId))
            .ToListAsync();

        var acceptedIds = new List<long>();

        foreach (var enrollment in pending)
        {
            enrollment.IsAccepted = true;
            enrollment.DoctorAcceptedId = doctorId;
            acceptedIds.Add(enrollment.Id);
        }

        await _context.SaveChangesAsync();
        return acceptedIds;
    }

    public async Task<BulkAcceptResultDTO?> AcceptRequestsByCardIdsAsync(
        long? subjectOwnerId,
        long doctorId,
        IReadOnlyList<string> studentCardIds)
    {
        if (doctorId <= 0 || (subjectOwnerId.HasValue && subjectOwnerId.Value <= 0))
        {
            return null;
        }

        List<long> scopeIds;

        if (subjectOwnerId.HasValue)
        {
            var enrolledSubject = await _context.EnrolledSubjects
                .Where(x => x.Id == subjectOwnerId.Value)
                .Select(x => x.SubjectId)
                .FirstOrDefaultAsync();

            if (enrolledSubject == 0 || !await CanManageAsync(enrolledSubject, doctorId))
            {
                return null;
            }

            scopeIds = new List<long> { subjectOwnerId.Value };
        }
        else
        {
            scopeIds = await ManagedEnrolledSubjectIdsAsync(doctorId);
            if (scopeIds.Count == 0)
            {
                return new BulkAcceptResultDTO();
            }
        }

        var normalizedCardIds = studentCardIds
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var enrollments = await _context.StudentSubjectEnrollments
            .Include(x => x.Student)
            .Where(x => scopeIds.Contains(x.SubjectOwnerId))
            .ToListAsync();

        var pending = enrollments.Where(x => !x.IsAccepted).ToList();

        var results = new List<BulkAcceptResultItemDTO>();

        if (normalizedCardIds.Count == 0)
        {
            foreach (var enrollment in pending)
            {
                enrollment.IsAccepted = true;
                enrollment.DoctorAcceptedId = doctorId;
                results.Add(new BulkAcceptResultItemDTO
                {
                    StudentCardId = enrollment.Student!.StudentCardId,
                    EnrollmentId = enrollment.Id,
                    Status = "Accepted"
                });
            }
        }
        else
        {
            foreach (var cardId in normalizedCardIds)
            {
                var matches = pending
                    .Where(e => e.Student!.StudentCardId.Equals(cardId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (matches.Count > 0)
                {
                    foreach (var enrollment in matches)
                    {
                        enrollment.IsAccepted = true;
                        enrollment.DoctorAcceptedId = doctorId;
                        results.Add(new BulkAcceptResultItemDTO
                        {
                            StudentCardId = cardId,
                            EnrollmentId = enrollment.Id,
                            Status = "Accepted"
                        });
                    }

                    continue;
                }

                var accepted = enrollments.FirstOrDefault(e =>
                    e.IsAccepted &&
                    e.Student!.StudentCardId.Equals(cardId, StringComparison.OrdinalIgnoreCase));

                results.Add(accepted is null
                    ? new BulkAcceptResultItemDTO
                    {
                        StudentCardId = cardId,
                        EnrollmentId = null,
                        Status = "NoPendingRequest"
                    }
                    : new BulkAcceptResultItemDTO
                    {
                        StudentCardId = cardId,
                        EnrollmentId = accepted.Id,
                        Status = "AlreadyAccepted"
                    });
            }
        }

        await _context.SaveChangesAsync();

        var acceptedCount = results.Count(r => r.Status == "Accepted");
        var skippedCount = results.Count - acceptedCount;

        return new BulkAcceptResultDTO
        {
            AcceptedCount = acceptedCount,
            SkippedCount = skippedCount,
            Results = results
        };
    }

    public async Task<IReadOnlyList<EnrollmentAcceptanceNotificationDTO>> GetAcceptanceNotificationInfoAsync(
        IReadOnlyList<long> enrollmentIds)
    {
        if (enrollmentIds is null || enrollmentIds.Count == 0)
        {
            return Array.Empty<EnrollmentAcceptanceNotificationDTO>();
        }

        return await _context.StudentSubjectEnrollments
            .Where(x => enrollmentIds.Contains(x.Id) && x.IsAccepted)
            .Include(x => x.Student).ThenInclude(x => x.User)
            .Include(x => x.EnrolledSubject).ThenInclude(x => x.Subject)
            .Where(x => x.Student!.User != null
                     && !string.IsNullOrWhiteSpace(x.Student.User.Email)
                     && x.Student.User.EmailConfirmed
                     && x.EnrolledSubject!.Subject != null
                     && !x.EnrolledSubject.Subject.IsDeleted)
            .Select(x => new EnrollmentAcceptanceNotificationDTO
            {
                StudentEmail = x.Student!.User!.Email!,
                SubjectName = x.EnrolledSubject!.Subject!.Name
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AcceptedStudentResponseDTO>> GetAcceptedStudentsAsync(
        long subjectOwnerId,
        long doctorId)
    {
        if (subjectOwnerId <= 0 || doctorId <= 0)
        {
            return Array.Empty<AcceptedStudentResponseDTO>();
        }

        var subjectId = await _context.EnrolledSubjects
            .Where(x => x.Id == subjectOwnerId)
            .Select(x => (long?)x.SubjectId)
            .FirstOrDefaultAsync();

        if (!subjectId.HasValue || !await CanManageAsync(subjectId.Value, doctorId))
        {
            return Array.Empty<AcceptedStudentResponseDTO>();
        }

        return await _context.StudentSubjectEnrollments
            .Where(x => x.SubjectOwnerId == subjectOwnerId && x.IsAccepted)
            .OrderBy(x => x.Student!.User!.UserName)
            .Select(x => new AcceptedStudentResponseDTO
            {
                StudentId = x.StudentId,
                StudentCardId = x.Student!.StudentCardId,
                Name = x.Student.User!.UserName!,
                SubjectOwnerId = x.SubjectOwnerId,
                SubjectId = x.EnrolledSubject!.SubjectId,
                SubjectName = x.EnrolledSubject.Subject!.Name
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<AcceptedStudentResponseDTO>> GetAllAcceptedStudentsAsync(long doctorId)
    {
        if (doctorId <= 0)
        {
            return Array.Empty<AcceptedStudentResponseDTO>();
        }

        var managedSubjectIds = await ManagedSubjectIdsAsync(doctorId);
        if (managedSubjectIds.Count == 0)
        {
            return Array.Empty<AcceptedStudentResponseDTO>();
        }

        return await _context.StudentSubjectEnrollments
            .Where(x => x.IsAccepted && managedSubjectIds.Contains(x.EnrolledSubject!.SubjectId))
            .OrderBy(x => x.EnrolledSubject!.Subject!.Name)
            .ThenBy(x => x.Student!.User!.UserName)
            .Select(x => new AcceptedStudentResponseDTO
            {
                StudentId = x.StudentId,
                StudentCardId = x.Student!.StudentCardId,
                Name = x.Student.User!.UserName!,
                SubjectOwnerId = x.SubjectOwnerId,
                SubjectId = x.EnrolledSubject!.SubjectId,
                SubjectName = x.EnrolledSubject.Subject!.Name
            })
            .ToListAsync();
    }

    public async Task<IReadOnlyList<StudentEnrolledSubjectResponseDTO>> GetEnrolledSubjectsForStudentAsync(
        long studentId,
        string? name,
        long[]? departmentIds,
        string? status)
    {
        if (studentId <= 0)
        {
            return Array.Empty<StudentEnrolledSubjectResponseDTO>();
        }

        // Get enrollments for this student first (for status filtering)
        var studentEnrollments = await _context.StudentSubjectEnrollments
            .Where(sse => sse.StudentId == studentId)
            .Select(sse => new { sse.SubjectOwnerId, sse.IsAccepted })
            .ToDictionaryAsync(x => x.SubjectOwnerId, x => x.IsAccepted);

        // Get doctor members for all enrolled subjects
        var doctorMembers = await _context.SubjectDoctorMembers
            .Where(sdm => sdm.Role == SubjectDoctorRole.Doctor && !sdm.Doctor!.IsDeleted)
            .Select(sdm => new { sdm.EnrolledSubjectId, DoctorName = sdm.Doctor!.User!.UserName! })
            .ToListAsync();

        var taMembers = await _context.SubjectDoctorMembers
            .Where(sdm => sdm.Role == SubjectDoctorRole.TA && !sdm.Doctor!.IsDeleted)
            .Select(sdm => new { sdm.EnrolledSubjectId, TaName = sdm.Doctor!.User!.UserName! })
            .ToListAsync();

        var doctorLookup = doctorMembers.ToLookup(x => x.EnrolledSubjectId, x => x.DoctorName);
        var taLookup = taMembers.ToLookup(x => x.EnrolledSubjectId, x => x.TaName);

        var query = _context.EnrolledSubjects
            .Where(es => !es.Subject!.IsDeleted && !es.Doctor!.IsDeleted)
            .Select(es => new
            {
                es.Id,
                es.SubjectId,
                SubjectName = es.Subject!.Name,
                SubjectDepartments = es.Subject!.SubjectDepartments
                    .Select(sd => sd.DepartmentId)
                    .ToList(),
                DepartmentNames = es.Subject!.SubjectDepartments
                    .OrderBy(sd => sd.Department!.Name)
                    .Select(sd => sd.Department!.Name)
                    .ToList(),
                OwnerDoctorName = es.Doctor!.User!.UserName!
            });

        if (!string.IsNullOrWhiteSpace(name))
        {
            var searchName = name.Trim();
            query = query.Where(x => x.SubjectName.Contains(searchName));
        }

        if (departmentIds is { Length: > 0 })
        {
            query = query.Where(x => x.SubjectDepartments.Any(d => departmentIds.Contains(d)));
        }

        var rawResults = await query
            .OrderBy(x => x.SubjectName)
            .ThenBy(x => x.SubjectId)
            .ToListAsync();

        var statusFilter = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();

        return rawResults
            .Where(x =>
            {
                var hasEnrollment = studentEnrollments.ContainsKey(x.Id);
                var isAccepted = hasEnrollment && studentEnrollments[x.Id];

                return statusFilter switch
                {
                    "not-joined-yet" => !hasEnrollment,
                    "requested" => hasEnrollment && !isAccepted,
                    "joined" => hasEnrollment && isAccepted,
                    _ => true
                };
            })
            .Select(x =>
            {
                var doctorNames = new[] { x.OwnerDoctorName }
                    .Concat(doctorLookup[x.Id])
                    .Distinct()
                    .OrderBy(n => n)
                    .ToList();

                var taNames = taLookup[x.Id]
                    .Distinct()
                    .OrderBy(n => n)
                    .ToList();

                var hasEnrollment = studentEnrollments.ContainsKey(x.Id);
                var isAccepted = hasEnrollment && studentEnrollments[x.Id];

                var enrollmentStatus = !hasEnrollment
                    ? "not joined yet"
                    : isAccepted
                        ? "joined"
                        : "requested";

                return new StudentEnrolledSubjectResponseDTO
                {
                    EnrolledSubjectId = x.Id,
                    SubjectName = x.SubjectName,
                    DoctorNames = doctorNames,
                    TaNames = taNames,
                    DepartmentNames = x.DepartmentNames,
                    Status = enrollmentStatus
                };
            })
            .ToList();
    }

    public Task<bool> ExistsByNameAsync(
        string name,
        long[] departmentIds,
        long? excludeId = null) =>
        _context.SubjectDepartments
            .AnyAsync(x => x.Subject!.Name == name
                        && departmentIds.Contains(x.DepartmentId)
                        && (!excludeId.HasValue || x.SubjectId != excludeId.Value));

    public async Task<SubjectResponseDTO> AddAsync(SubjectDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subject = new Subject
        {
            Name = dto.Name.Trim(),
            AdminId = dto.AdminId,
            IsOpen = dto.IsOpen,
            IsDeleted = false
        };

        foreach (var departmentId in dto.DepartmentIds.Distinct())
        {
            subject.SubjectDepartments.Add(new SubjectDepartment
            {
                DepartmentId = departmentId
            });
        }

        _context.Subjects.Add(subject);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return (await GetByIdAsync(subject.Id))!;
    }

    public async Task<SubjectResponseDTO?> UpdateAsync(long id, SubjectDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subject = await _context.Subjects
            .Include(x => x.SubjectDepartments)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (subject is null)
        {
            return null;
        }

        var requestedDepartmentIds = dto.DepartmentIds.Distinct().ToHashSet();

        subject.Name = dto.Name.Trim();
        subject.IsOpen = dto.IsOpen;

        var removedLinks = subject.SubjectDepartments
            .Where(x => !requestedDepartmentIds.Contains(x.DepartmentId))
            .ToList();

        foreach (var link in removedLinks)
        {
            subject.SubjectDepartments.Remove(link);
        }

        foreach (var departmentId in requestedDepartmentIds)
        {
            if (subject.SubjectDepartments.All(x => x.DepartmentId != departmentId))
            {
                subject.SubjectDepartments.Add(new SubjectDepartment
                {
                    DepartmentId = departmentId
                });
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetByIdAsync(id);
    }

    public async Task<bool> SoftDeleteAsync(long id)
    {
        var subject = await _context.Subjects
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

        if (subject is null)
        {
            return false;
        }

        subject.IsDeleted = true;
        await _context.SaveChangesAsync();

        return true;
    }

    private async Task<bool> CanManageAsync(long subjectId, long doctorId)
    {
        var owner = await _context.EnrolledSubjects
            .Where(x => x.SubjectId == subjectId)
            .Select(x => new { x.Id, x.DoctorId })
            .FirstOrDefaultAsync();

        if (owner is null)
        {
            return false;
        }

        return owner.DoctorId == doctorId ||
               await _context.SubjectDoctorMembers
                   .AnyAsync(x => x.EnrolledSubjectId == owner.Id && x.DoctorId == doctorId);
    }

    private async Task<List<long>> ManagedSubjectIdsAsync(long doctorId)
    {
        var owned = _context.EnrolledSubjects
            .Where(x => x.DoctorId == doctorId)
            .Select(x => x.SubjectId);
        var member = _context.SubjectDoctorMembers
            .Where(x => x.DoctorId == doctorId)
            .Join(
                _context.EnrolledSubjects,
                m => m.EnrolledSubjectId,
                o => o.Id,
                (m, o) => o.SubjectId);

        return await owned.Concat(member).Distinct().ToListAsync();
    }

    private async Task<List<long>> ManagedEnrolledSubjectIdsAsync(long doctorId)
    {
        var owned = _context.EnrolledSubjects
            .Where(x => x.DoctorId == doctorId)
            .Select(x => x.Id);
        var member = _context.SubjectDoctorMembers
            .Where(x => x.DoctorId == doctorId)
            .Select(x => x.EnrolledSubjectId);

        return await owned.Concat(member).Distinct().ToListAsync();
    }

    private static System.Linq.Expressions.Expression<Func<Subject, SubjectResponseDTO>> ProjectToDto() =>
        x => new SubjectResponseDTO
        {
            Id = x.Id,
            Name = x.Name,
            DepartmentIds = x.SubjectDepartments
                .OrderBy(sd => sd.DepartmentId)
                .Select(sd => sd.DepartmentId)
                .ToList(),
            AdminId = x.AdminId,
            IsOpen = x.IsOpen,
            IsDeleted = x.IsDeleted,
            Status = !x.IsOpen
                ? SubjectStatus.Closed
                : x.EnrolledSubjects.Any()
                    ? SubjectStatus.Chosen
                    : SubjectStatus.Opened,
            DepartmentNames = x.SubjectDepartments
                .OrderBy(sd => sd.DepartmentId)
                .Select(sd => sd.Department!.Name)
                .ToList()
        };

    private static bool IsSubjectAlreadyOwned(SqlException exception) =>
        exception.Number is 2601 or 2627;

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
