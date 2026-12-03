namespace DataAccess_Layer.Entities;

public class Subject
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public long AdminId { get; set; }
    public bool IsOpen { get; set; } = false;
    public bool IsDeleted { get; set; } = false;

    public ICollection<SubjectDepartment> SubjectDepartments { get; set; } =
        new List<SubjectDepartment>();

    public ICollection<EnrolledSubject> EnrolledSubjects { get; set; } =
        new List<EnrolledSubject>();

    public Admin? Admin { get; set; }
}
