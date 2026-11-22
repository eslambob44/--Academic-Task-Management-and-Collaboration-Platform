using Business_Layer.Services;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsDepartmentTests
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly clsDepartment _department;

    public clsDepartmentTests()
    {
        _departmentRepository = Substitute.For<IDepartmentRepository>();
        _department = new clsDepartment(_departmentRepository);
    }

    [Fact]
    public async Task FindById_ReturnsRepositoryResult()
    {
        var dto = new DepartmentDto { Id = 3, Name = "Electrical Power" };
        _departmentRepository.GetByIdAsync(3)
            .Returns(Task.FromResult<DepartmentDto?>(dto));

        var result = await _department.findById(3);

        Assert.Same(dto, result);
        await _departmentRepository.Received(1).GetByIdAsync(3);
    }

    [Fact]
    public async Task FindById_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _departmentRepository.GetByIdAsync(999)
            .Returns(Task.FromResult<DepartmentDto?>(null));

        var result = await _department.findById(999);

        Assert.Null(result);
        await _departmentRepository.Received(1).GetByIdAsync(999);
    }

    [Fact]
    public async Task FindByName_ReturnsRepositoryResult()
    {
        var dto = new DepartmentDto { Id = 3, Name = "Electrical Power" };
        _departmentRepository.GetByNameAsync("Electrical Power")
            .Returns(Task.FromResult<DepartmentDto?>(dto));

        var result = await _department.findByName("Electrical Power");

        Assert.Same(dto, result);
        await _departmentRepository.Received(1).GetByNameAsync("Electrical Power");
    }

    [Fact]
    public async Task FindByName_ReturnsNull_WhenRepositoryReturnsNull()
    {
        _departmentRepository.GetByNameAsync("Unknown")
            .Returns(Task.FromResult<DepartmentDto?>(null));

        var result = await _department.findByName("Unknown");

        Assert.Null(result);
        await _departmentRepository.Received(1).GetByNameAsync("Unknown");
    }

    [Fact]
    public async Task GetAll_ReturnsRepositoryList()
    {
        IReadOnlyList<DepartmentDto> departments = new List<DepartmentDto>
        {
            new() { Id = 2, Name = "Communication" },
            new() { Id = 3, Name = "Electrical Power" }
        };
        _departmentRepository.GetAllAsync().Returns(Task.FromResult(departments));

        var result = await _department.getAll();

        Assert.Same(departments, result);
        await _departmentRepository.Received(1).GetAllAsync();
    }
}
