using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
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
            DepartmentNames = x.SubjectDepartments
                .OrderBy(sd => sd.DepartmentId)
                .Select(sd => sd.Department!.Name)
                .ToList()
        };
}
