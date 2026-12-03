namespace DataAccess_Layer.Entities;

public class EnrolledSubject
{
    public long Id { get; set; }
    public long SubjectId { get; set; }
    public long DoctorId { get; set; }

    public Subject? Subject { get; set; }
    public Doctor? Doctor { get; set; }
}
