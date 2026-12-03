namespace DataAccess_Layer.Entities;

public class SubjectDoctorMember
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public long DoctorId { get; set; }
    public SubjectDoctorRole Role { get; set; }

    public EnrolledSubject? EnrolledSubject { get; set; }
    public Doctor? Doctor { get; set; }
}
