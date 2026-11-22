using DataAccess_Layer.Entities;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.EntityFrameworkCore;

namespace DataAccess_Layer;

public class clsDepartmentRepository : IDepartmentRepository
{
    private readonly ApplicationDbContext _context;

    public clsDepartmentRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<DepartmentDto?> GetByIdAsync(long id) =>
        _context.Departments
            .Where(x => x.Id == id)
            .Select(x => new DepartmentDto
            {
                Id = x.Id,
                Name = x.Name
            })
            .FirstOrDefaultAsync();

    public Task<DepartmentDto?> GetByNameAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult<DepartmentDto?>(null);
        }

        var normalized = name.Trim().ToLower();

        return _context.Departments
            .Where(x => x.Name.ToLower() == normalized)
            .Select(x => new DepartmentDto
            {
                Id = x.Id,
                Name = x.Name
            })
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync() =>
        await _context.Departments
            .OrderBy(x => x.Name)
            .Select(x => new DepartmentDto
            {
                Id = x.Id,
                Name = x.Name
            })
            .ToListAsync();
}
