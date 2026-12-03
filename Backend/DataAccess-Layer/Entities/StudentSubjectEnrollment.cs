namespace DataAccess_Layer.Entities;

public class StudentSubjectEnrollment
{
    public long Id { get; set; }
    public long SubjectOwnerId { get; set; }
    public long StudentId { get; set; }
    public bool IsAccepted { get; set; }
    public long? DoctorAcceptedId { get; set; }

    public EnrolledSubject? EnrolledSubject { get; set; }
    public Student? Student { get; set; }
    public Doctor? DoctorAccepted { get; set; }
}
