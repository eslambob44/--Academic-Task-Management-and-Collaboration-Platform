using Business_Layer.Interfaces;
using Business_Layer.Services;
using DataAccess_Layer.Interfaces;
using DataAccess_Layer.Models;
using NSubstitute;
using Xunit;

namespace Test_Layer.Services;

public class clsSubjectTests
{
    private readonly ISubjectRepository _subjectRepository;
    private readonly IDepartment _department;
    private readonly clsSubject _subject;

    public clsSubjectTests()
    {
        _subjectRepository = Substitute.For<ISubjectRepository>();
        _department = Substitute.For<IDepartment>();
        _subject = new clsSubject(_subjectRepository, _department);

        _department.findById(Arg.Any<long>())
            .Returns(Task.FromResult<DepartmentDto?>(new DepartmentDto { Id = 1, Name = "Civil" }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateAsync_ForwardsIsOpenToRepository(bool isOpen)
    {
        SubjectDto? captured = null;
        _subjectRepository
            .AddAsync(Arg.Do<SubjectDto>(dto => captured = dto))
            .Returns(Task.FromResult(new SubjectResponseDTO
            {
                Id = 5,
                Name = "Embedded Systems",
                AdminId = 7,
                IsOpen = isOpen
            }));

        var (result, subject) = await _subject.CreateAsync(
            "Embedded Systems",
            new long[] { 1 },
            7,
            isOpen);

        Assert.True(result.Succeeded);
        Assert.NotNull(captured);
        Assert.Equal(isOpen, captured!.IsOpen);
        Assert.Equal(7, captured.AdminId);
        Assert.NotNull(subject);
        Assert.Equal(isOpen, subject!.IsOpen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_ForwardsIsOpenToRepository(bool isOpen)
    {
        _subjectRepository.GetByIdAsync(5)
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
            {
                Id = 5,
                Name = "Old name",
                AdminId = 7,
                IsOpen = !isOpen
            }));

        SubjectDto? captured = null;
        _subjectRepository
            .UpdateAsync(5, Arg.Do<SubjectDto>(dto => captured = dto))
            .Returns(Task.FromResult<SubjectResponseDTO?>(new SubjectResponseDTO
            {
                Id = 5,
                Name = "New name",
                AdminId = 7,
                IsOpen = isOpen
            }));

        var (result, subject) = await _subject.UpdateAsync(
            5,
            "New name",
            new long[] { 1 },
            isOpen);

        Assert.True(result.Succeeded);
        Assert.NotNull(captured);
        Assert.Equal(isOpen, captured!.IsOpen);
        Assert.Equal(7, captured.AdminId);
        Assert.NotNull(subject);
        Assert.Equal(isOpen, subject!.IsOpen);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsSubjectNotFound_WhenSubjectIsMissing()
    {
        _subjectRepository.GetByIdAsync(404)
            .Returns(Task.FromResult<SubjectResponseDTO?>(null));

        var (result, subject) = await _subject.UpdateAsync(
            404,
            "Embedded Systems",
            new long[] { 1 },
            true);

        Assert.False(result.Succeeded);
        Assert.Equal("SubjectNotFound", result.ErrorCode);
        Assert.Null(subject);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsSubjectsWithTheirIsOpenState()
    {
        IReadOnlyList<SubjectResponseDTO> subjects = new List<SubjectResponseDTO>
        {
            new() { Id = 1, Name = "Embedded Systems", IsOpen = true },
            new() { Id = 2, Name = "Computer Networks", IsOpen = false }
        };
        _subjectRepository.GetAllAsync().Returns(Task.FromResult(subjects));

        var result = await _subject.GetAllAsync();

        Assert.Same(subjects, result);
        Assert.True(result[0].IsOpen);
        Assert.False(result[1].IsOpen);
    }

}
