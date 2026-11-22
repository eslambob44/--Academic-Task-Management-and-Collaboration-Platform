using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IDepartment
{
    Task<DepartmentDto?> findById(long id);
    Task<DepartmentDto?> findByName(string name);
    Task<IReadOnlyList<DepartmentDto>> getAll();
}
