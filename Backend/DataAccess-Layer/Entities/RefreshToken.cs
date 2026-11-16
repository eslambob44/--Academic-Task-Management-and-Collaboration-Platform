using Microsoft.AspNetCore.Identity;

namespace DataAccess_Layer.Entities;

public class RefreshToken
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }

    public IdentityUser<long>? User { get; set; }
}
