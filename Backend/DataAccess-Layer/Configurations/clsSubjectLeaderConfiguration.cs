using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsSubjectLeaderConfiguration : IEntityTypeConfiguration<SubjectLeader>
{
    public void Configure(EntityTypeBuilder<SubjectLeader> builder)
    {
        builder.ToTable("SubjectLeaders");

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SubjectId, x.StudentId })
            .IsUnique();
        builder.HasIndex(x => x.StudentId);

        builder.HasOne(x => x.Subject)
            .WithMany()
            .HasForeignKey(x => x.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Student)
            .WithMany()
            .HasForeignKey(x => x.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
