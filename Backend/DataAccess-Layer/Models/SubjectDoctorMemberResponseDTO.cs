using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Models;

public class SubjectDoctorMemberResponseDTO
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public long DoctorId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public SubjectDoctorRole Role { get; set; }
}
