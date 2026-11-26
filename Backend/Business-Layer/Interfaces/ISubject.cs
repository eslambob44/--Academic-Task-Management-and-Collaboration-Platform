using Business_Layer.Models;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface ISubject
{
    Task<IReadOnlyList<SubjectResponseDTO>> GetAllAsync();

    Task<(OperationResult Result, SubjectResponseDTO? Subject)> CreateAsync(
        string name,
        long[] departmentIds,
        long adminId,
        bool isOpen);

    Task<(OperationResult Result, SubjectResponseDTO? Subject)> UpdateAsync(
        long subjectId,
        string name,
        long[] departmentIds,
        bool isOpen);

    Task<OperationResult> SoftDeleteAsync(long subjectId);
}
