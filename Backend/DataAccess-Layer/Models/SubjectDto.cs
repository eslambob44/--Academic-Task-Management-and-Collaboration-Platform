namespace DataAccess_Layer.Models;

public class SubjectDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<long> DepartmentIds { get; set; } = new();
    public long AdminId { get; set; }
    public bool IsOpen { get; set; } = false;
    public bool IsDeleted { get; set; } = false;
}
