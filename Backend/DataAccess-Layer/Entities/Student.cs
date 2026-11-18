using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Entities;

public class Student
{
    public long Id { get; set; }
    public long UserId { get; set; }

    public IdentityUser<long>? User { get; set; }
}
