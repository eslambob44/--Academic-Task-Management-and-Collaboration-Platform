using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsAssignmentAiGradingPreferenceConfiguration : IEntityTypeConfiguration<AssignmentAiGradingPreference>
{
    public void Configure(EntityTypeBuilder<AssignmentAiGradingPreference> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DoctorInstructions)
            .HasMaxLength(5000);

        builder.HasIndex(x => x.AssignmentId)
            .IsUnique();

        builder.HasOne(x => x.Assignment)
            .WithOne()
            .HasForeignKey<AssignmentAiGradingPreference>(x => x.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ModelAnswerFile)
            .WithMany()
            .HasForeignKey(x => x.ModelAnswerFileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
