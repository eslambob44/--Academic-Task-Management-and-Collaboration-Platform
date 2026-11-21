using System;

namespace DataAccess_Layer.Entities
{
    public class PasswordResetCode
    {
        public long Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string CodeHash { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public int FailedAttempts { get; set; }
    }
}
