using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsStudentSubjectEnrollmentConfiguration : IEntityTypeConfiguration<StudentSubjectEnrollment>
{
    public void Configure(EntityTypeBuilder<StudentSubjectEnrollment> builder)
    {
        builder.ToTable("studentSubjectEnrollment");

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SubjectOwnerId, x.StudentId })
            .IsUnique();
        builder.HasIndex(x => x.StudentId);
        builder.HasIndex(x => x.DoctorAcceptedId);

        builder.Property(x => x.IsAccepted)
            .IsRequired();

        builder.HasOne(x => x.EnrolledSubject)
            .WithMany()
            .HasForeignKey(x => x.SubjectOwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DoctorAccepted)
            .WithMany()
            .HasForeignKey(x => x.DoctorAcceptedId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
