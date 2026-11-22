using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsDepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(x => x.Name).IsUnique();

        builder.HasData(
            new Department { Id = 1, Name = "Computer & Control" },
            new Department { Id = 2, Name = "Communication" },
            new Department { Id = 3, Name = "Electrical Power" },
            new Department { Id = 4, Name = "Mechanical Power" },
            new Department { Id = 5, Name = "Mechanical Design" });
    }
}
