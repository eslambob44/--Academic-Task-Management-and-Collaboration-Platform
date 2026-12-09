using DataAccess_Layer.Entities;
using DataAccess_Layer.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsAiGradingSessionConfiguration : IEntityTypeConfiguration<AiGradingSession>
{
    public void Configure(EntityTypeBuilder<AiGradingSession> builder)
    {
        builder.ToTable("AiGradingSessions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RequestId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(x => x.AssignmentId)
            .IsRequired();

        builder.Property(x => x.DoctorId)
            .IsRequired();

        builder.Property(x => x.Instructions)
            .HasMaxLength(2000);

        builder.Property(x => x.Status)
            .HasDefaultValue(AiGradingSessionStatus.Pending)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.StartedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(x => x.CompletedAtUtc)
            .HasColumnType("datetime2");

        builder.Property(x => x.ExpiresAtUtc)
            .HasColumnType("datetime2")
            .IsRequired();

        builder.Property(x => x.TotalSubmissions)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.GradedCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Assignment)
            .WithMany()
            .HasForeignKey(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Doctor)
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.RequestId);
        builder.HasIndex(x => new { x.AssignmentId, x.Status });

        // Filtered unique index for concurrency lock - one Pending/Running session per assignment
        builder.HasIndex(x => x.AssignmentId)
            .IsUnique()
            .HasFilter("[Status] IN (0,1)")
            .HasDatabaseName("UX_AiGradingSessions_ActiveAssignment");
    }
}
