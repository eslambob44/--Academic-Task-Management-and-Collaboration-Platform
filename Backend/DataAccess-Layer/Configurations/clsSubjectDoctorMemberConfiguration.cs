using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsSubjectDoctorMemberConfiguration : IEntityTypeConfiguration<SubjectDoctorMember>
{
    public void Configure(EntityTypeBuilder<SubjectDoctorMember> builder)
    {
        builder.ToTable("SubjectDoctorMembers");

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.EnrolledSubjectId, x.DoctorId })
            .IsUnique();
        builder.HasIndex(x => x.DoctorId);

        builder.Property(x => x.Role)
            .IsRequired();

        builder.HasOne(x => x.EnrolledSubject)
            .WithMany()
            .HasForeignKey(x => x.EnrolledSubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Doctor)
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
