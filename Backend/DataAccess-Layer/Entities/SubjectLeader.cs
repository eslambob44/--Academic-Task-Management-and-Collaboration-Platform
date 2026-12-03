namespace DataAccess_Layer.Entities;

public class SubjectLeader
{
    public long Id { get; set; }
    public long EnrolledSubjectId { get; set; }
    public long StudentId { get; set; }

    public EnrolledSubject? EnrolledSubject { get; set; }
    public Student? Student { get; set; }
}
