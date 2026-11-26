using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsSubjectDepartmentConfiguration : IEntityTypeConfiguration<SubjectDepartment>
{
    public void Configure(EntityTypeBuilder<SubjectDepartment> builder)
    {
        builder.ToTable("SubjectDepartments");

        builder.HasKey(x => new { x.SubjectId, x.DepartmentId });

        builder.HasOne(x => x.Subject)
            .WithMany(x => x.SubjectDepartments)
            .HasForeignKey(x => x.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
