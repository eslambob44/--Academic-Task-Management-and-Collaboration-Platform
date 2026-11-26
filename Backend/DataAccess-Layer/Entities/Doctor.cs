using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Entities;

public class Doctor
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long AdminId { get; set; }
    public long DepartmentId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool IsDeleted { get; set; } = false;

    public IdentityUser<long>? User { get; set; }
    public Admin? Admin { get; set; }
    public Department? Department { get; set; }
}
