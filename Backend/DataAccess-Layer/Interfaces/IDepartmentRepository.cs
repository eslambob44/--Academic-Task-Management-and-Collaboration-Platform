using DataAccess_Layer.Models;

namespace DataAccess_Layer.Interfaces;

public interface IDepartmentRepository
{
    Task<DepartmentDto?> GetByIdAsync(long id);
    Task<DepartmentDto?> GetByNameAsync(string name);
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync();
}
