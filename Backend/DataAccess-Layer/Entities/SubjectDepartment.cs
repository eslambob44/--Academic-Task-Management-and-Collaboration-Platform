namespace DataAccess_Layer.Entities;

public class SubjectDepartment
{
    public long SubjectId { get; set; }
    public long DepartmentId { get; set; }

    public Subject? Subject { get; set; }
    public Department? Department { get; set; }
}
