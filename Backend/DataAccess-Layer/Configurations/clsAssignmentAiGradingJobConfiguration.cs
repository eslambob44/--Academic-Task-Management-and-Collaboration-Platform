using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsAssignmentAiGradingJobConfiguration : IEntityTypeConfiguration<AssignmentAiGradingJob>
{
    public void Configure(EntityTypeBuilder<AssignmentAiGradingJob> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(x => x.SubmissionGradesCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        builder.HasIndex(x => x.AssignmentId);
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.Assignment)
            .WithMany()
            .HasForeignKey(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}