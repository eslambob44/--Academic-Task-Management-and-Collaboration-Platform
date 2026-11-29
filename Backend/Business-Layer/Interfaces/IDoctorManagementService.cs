using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IDoctorManagementService
{
    Task<OperationResult> UpdateAsync(long doctorId, string userName, string email, long departmentId);
    Task<OperationResult> ChangeNameAsync(long doctorId, string userName);
    Task<OperationResult> ChangePasswordAsync(long doctorId, string currentPassword, string newPassword);
    Task<OperationResult> SoftDeleteAsync(long doctorId);
}
