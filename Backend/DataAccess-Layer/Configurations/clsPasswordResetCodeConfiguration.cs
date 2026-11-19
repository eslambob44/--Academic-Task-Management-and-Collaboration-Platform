using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DataAccess_Layer.Entities;

namespace DataAccess_Layer.Configurations
{
    public class clsPasswordResetCodeConfiguration : IEntityTypeConfiguration<PasswordResetCode>
    {
        public void Configure(EntityTypeBuilder<PasswordResetCode> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Email).IsRequired().HasMaxLength(256);
            builder.Property(x => x.CodeHash).IsRequired().HasMaxLength(256);
            builder.HasIndex(x => x.Email);
        }
    }
}
