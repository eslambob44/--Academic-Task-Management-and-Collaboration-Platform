using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IDoctorManagementService
{
    Task<OperationResult> UpdateAsync(long doctorId, string userName, string email, long departmentId);
    Task<OperationResult> SoftDeleteAsync(long doctorId);
}
