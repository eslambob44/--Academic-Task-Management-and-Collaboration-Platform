using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsDriveFolderConfiguration : IEntityTypeConfiguration<DriveFolder>
{
    public void Configure(EntityTypeBuilder<DriveFolder> builder)
    {
        builder.ToTable("DriveFolders");

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.UploadId).IsUnique();
        builder.HasIndex(x => x.DriveFolderId).IsUnique();
        builder.HasIndex(x => x.EnrolledSubjectId);
        builder.HasIndex(x => new { x.IsUsed, x.CreatedAtUtc });

        builder.Property(x => x.UploadId)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.DriveFolderId)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.Purpose)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(255);

        builder.Property(x => x.IsUsed)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired()
            .HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.EnrolledSubject)
            .WithMany()
            .HasForeignKey(x => x.EnrolledSubjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
