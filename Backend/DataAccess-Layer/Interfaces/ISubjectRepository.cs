using DataAccess_Layer.Models;

namespace DataAccess_Layer.Interfaces;

public interface ISubjectRepository
{
    Task<SubjectResponseDTO?> GetByIdAsync(long id);
    Task<IReadOnlyList<SubjectResponseDTO>> GetAllAsync();
    Task<bool> ExistsByNameAsync(string name, long[] departmentIds, long? excludeId = null);
    Task<SubjectResponseDTO> AddAsync(SubjectDto dto);
    Task<SubjectResponseDTO?> UpdateAsync(long id, SubjectDto dto);
    Task<bool> SoftDeleteAsync(long id);
}
