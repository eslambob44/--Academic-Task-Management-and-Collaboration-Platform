using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Entities;

public class Admin
{
    public long Id { get; set; }
    public long UserId { get; set; }

    public IdentityUser<long>? User { get; set; }
    public ICollection<Doctor> Doctors { get; set; } = new List<Doctor>();
}
