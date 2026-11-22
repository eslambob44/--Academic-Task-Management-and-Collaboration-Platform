using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Identity;

namespace Business_Layer.Interfaces;

public interface IDoctor : IProfile
{
    long AdminId { get; }
    long DepartmentId { get; }
    void CopyFromDto(DoctorDto dto);
    DoctorDto GetDTO();
    Task<DoctorResponseDTO?> findById(long Id);
    Task<DoctorResponseDTO?> findByUserId(long UserId);
    Task<DoctorResponseDTO?> findByEmail(string Email);
    Task<IReadOnlyList<DoctorResponseDTO>> getAll();
    Task<IdentityResult> AddAsync(string Password);
}
