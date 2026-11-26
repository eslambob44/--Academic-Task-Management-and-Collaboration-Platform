using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;

namespace Business_Layer.Services;

public class clsSubject : ISubject
{
    private const int MaxNameLength = 100;

    private readonly ISubjectRepository _subjectRepository;
    private readonly IDepartment _department;

    public clsSubject(ISubjectRepository subjectRepository, IDepartment department)
    {
        _subjectRepository = subjectRepository;
        _department = department;
    }

    public Task<IReadOnlyList<SubjectResponseDTO>> GetAllAsync() =>
        _subjectRepository.GetAllAsync();

    public async Task<(OperationResult Result, SubjectResponseDTO? Subject)> CreateAsync(
        string name,
        long[] departmentIds,
        long adminId,
        bool isOpen)
    {
        var ids = NormalizeDepartmentIds(departmentIds);

        if (adminId <= 0 || string.IsNullOrWhiteSpace(name) || ids.Length == 0)
        {
            return Failure("InvalidRequest", "Subject name, departments and admin are required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > MaxNameLength)
        {
            return Failure("InvalidName", $"Subject name must not exceed {MaxNameLength} characters.");
        }

        foreach (var id in ids)
        {
            var department = await _department.findById(id);
            if (department is null)
            {
                return Failure("DepartmentNotFound", "A selected department could not be found.");
            }
        }

        if (await _subjectRepository.ExistsByNameAsync(trimmedName, ids))
        {
            return Failure(
                "DuplicateSubjectName",
                "A subject with this name already exists in a selected department.");
        }

        var created = await _subjectRepository.AddAsync(new SubjectDto
        {
            Name = trimmedName,
            DepartmentIds = ids.ToList(),
            AdminId = adminId,
            IsOpen = isOpen,
            IsDeleted = false
        });

        return (OperationResult.Success(), created);
    }

    public async Task<(OperationResult Result, SubjectResponseDTO? Subject)> UpdateAsync(
        long subjectId,
        string name,
        long[] departmentIds,
        bool isOpen)
    {
        var ids = NormalizeDepartmentIds(departmentIds);

        if (subjectId <= 0 || string.IsNullOrWhiteSpace(name) || ids.Length == 0)
        {
            return Failure("InvalidRequest", "Subject, name and departments are required.");
        }

        var existing = await _subjectRepository.GetByIdAsync(subjectId);
        if (existing is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > MaxNameLength)
        {
            return Failure("InvalidName", $"Subject name must not exceed {MaxNameLength} characters.");
        }

        foreach (var id in ids)
        {
            var department = await _department.findById(id);
            if (department is null)
            {
                return Failure("DepartmentNotFound", "A selected department could not be found.");
            }
        }

        if (await _subjectRepository.ExistsByNameAsync(trimmedName, ids, subjectId))
        {
            return Failure(
                "DuplicateSubjectName",
                "A subject with this name already exists in a selected department.");
        }

        var updated = await _subjectRepository.UpdateAsync(subjectId, new SubjectDto
        {
            Name = trimmedName,
            DepartmentIds = ids.ToList(),
            AdminId = existing.AdminId,
            IsOpen = isOpen,
            IsDeleted = false
        });

        if (updated is null)
        {
            return Failure("SubjectNotFound", "The subject could not be found.");
        }

        return (OperationResult.Success(), updated);
    }

    public async Task<OperationResult> SoftDeleteAsync(long subjectId)
    {
        if (subjectId <= 0)
        {
            return OperationResult.Failed("InvalidRequest", "Subject is required.");
        }

        var existing = await _subjectRepository.GetByIdAsync(subjectId);
        if (existing is null)
        {
            return OperationResult.Failed("SubjectNotFound", "The subject could not be found.");
        }

        var deleted = await _subjectRepository.SoftDeleteAsync(subjectId);
        if (!deleted)
        {
            return OperationResult.Failed("SubjectNotFound", "The subject could not be found.");
        }

        return OperationResult.Success();
    }

    private static long[] NormalizeDepartmentIds(long[] departmentIds)
    {
        if (departmentIds is null || departmentIds.Length == 0)
        {
            return Array.Empty<long>();
        }

        if (departmentIds.Any(id => id <= 0))
        {
            return Array.Empty<long>();
        }

        return departmentIds.Distinct().OrderBy(id => id).ToArray();
    }

    private static (OperationResult Result, SubjectResponseDTO? Subject) Failure(
        string errorCode,
        string description) =>
        (OperationResult.Failed(errorCode, description), null);
}
