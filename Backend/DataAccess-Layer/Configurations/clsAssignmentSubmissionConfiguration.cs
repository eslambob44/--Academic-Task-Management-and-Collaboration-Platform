using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsAssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        builder.ToTable("AssignmentSubmissions", t => t.HasCheckConstraint(
            "CK_AssignmentSubmissions_GradedBy",
            "[Grade] IS NULL OR [DoctorId] IS NOT NULL"));

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.AssignmentId, x.StudentId })
            .IsUnique();
        builder.HasIndex(x => x.AssignmentId);
        builder.HasIndex(x => x.StudentId);
        builder.HasIndex(x => x.DoctorId);
        builder.HasIndex(x => x.FolderId)
            .IsUnique();
        builder.HasIndex(x => x.AiGradingRequestId);

        builder.Property(x => x.FolderId)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.SubmittedAtUtc)
            .IsRequired()
            .HasDefaultValueSql("SYSUTCDATETIME()");

        builder.Property(x => x.Grade)
            .HasPrecision(5, 2);

        builder.Property(x => x.Feedback)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Assignment)
            .WithMany(x => x.Submissions)
            .HasForeignKey(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Doctor)
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DriveFolder)
            .WithOne()
            .HasForeignKey<AssignmentSubmission>(x => x.FolderId)
            .HasPrincipalKey<DriveFolder>(x => x.DriveFolderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
