namespace DataAccess_Layer.Entities;

public class Department
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<Doctor> Doctors { get; set; } = new List<Doctor>();
    public ICollection<Student> Students { get; set; } = new List<Student>();
}
