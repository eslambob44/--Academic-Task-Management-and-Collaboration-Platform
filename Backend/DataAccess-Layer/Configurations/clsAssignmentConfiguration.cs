using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsAssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> builder)
    {
        builder.ToTable("Assignments", t => t.HasCheckConstraint(
            "CK_Assignments_AddedBy",
            "([AddedDoctorId] IS NOT NULL AND [AddedLeaderId] IS NULL) OR ([AddedDoctorId] IS NULL AND [AddedLeaderId] IS NOT NULL)"));

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.SubjectOwnerId);
        builder.HasIndex(x => x.DriveFolderId);
        builder.HasIndex(x => x.AddedDoctorId);
        builder.HasIndex(x => x.AddedLeaderId);
        builder.HasIndex(x => new { x.SubjectOwnerId, x.Name })
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Description)
            .HasMaxLength(2000);

        builder.Property(x => x.SubmissionType)
            .IsRequired();

        builder.Property(x => x.MaxGrade)
            .IsRequired()
            .HasPrecision(5, 2);

        builder.Property(x => x.DeadlineUtc)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired()
            .HasDefaultValueSql("SYSUTCDATETIME()");

        builder.Property(x => x.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.AiInstructions)
            .HasMaxLength(2000);

        builder.Property(x => x.AiAnswerFileId)
            .IsRequired(false);

        builder.HasOne(x => x.EnrolledSubject)
            .WithMany()
            .HasForeignKey(x => x.SubjectOwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DriveFolder)
            .WithMany()
            .HasForeignKey(x => x.DriveFolderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AddedDoctor)
            .WithMany()
            .HasForeignKey(x => x.AddedDoctorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AddedLeader)
            .WithMany()
            .HasForeignKey(x => x.AddedLeaderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AiAnswerFile)
            .WithMany()
            .HasForeignKey(x => x.AiAnswerFileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
