using DataAccess_Layer.Entities;

namespace Business_Layer.Models;

public class SubjectDoctorMemberRequest
{
    public long DoctorId { get; set; }
    public SubjectDoctorRole Role { get; set; }
}
