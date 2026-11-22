using Business_Layer.Interfaces;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;

namespace Business_Layer.Services;

public class clsDepartment : IDepartment
{
    private readonly IDepartmentRepository _departmentRepository;

    public clsDepartment(IDepartmentRepository departmentRepository)
    {
        _departmentRepository = departmentRepository;
    }

    public Task<DepartmentDto?> findById(long id) =>
        _departmentRepository.GetByIdAsync(id);

    public Task<DepartmentDto?> findByName(string name) =>
        _departmentRepository.GetByNameAsync(name);

    public Task<IReadOnlyList<DepartmentDto>> getAll() =>
        _departmentRepository.GetAllAsync();
}
