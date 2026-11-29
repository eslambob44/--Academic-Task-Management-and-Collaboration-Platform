namespace DataAccess_Layer.Entities;

public class SubjectLeader
{
    public long Id { get; set; }
    public long SubjectId { get; set; }
    public long StudentId { get; set; }

    public Subject? Subject { get; set; }
    public Student? Student { get; set; }
}
