using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsSubjectOwnerConfiguration : IEntityTypeConfiguration<SubjectOwner>
{
    public void Configure(EntityTypeBuilder<SubjectOwner> builder)
    {
        builder.ToTable("EnrolledSubjects");

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.SubjectId).IsUnique();
        builder.HasIndex(x => x.DoctorId);

        builder.HasOne(x => x.Subject)
            .WithMany(x => x.SubjectOwners)
            .HasForeignKey(x => x.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Doctor)
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
