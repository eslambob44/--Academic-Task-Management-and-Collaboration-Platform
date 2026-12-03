using DataAccess_Layer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DataAccess_Layer.Configurations;

public class clsFileRecordConfiguration : IEntityTypeConfiguration<FileRecord>
{
    public void Configure(EntityTypeBuilder<FileRecord> builder)
    {
        builder.ToTable("Files");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.DriveFileId)
            .IsRequired()
            .HasMaxLength(256);

        builder.HasIndex(x => x.DriveFileId)
            .IsUnique();

        builder.Property(x => x.FileName)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(x => x.MimeType)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(x => x.SizeInBytes)
            .IsRequired();

        builder.Property(x => x.WebViewLink)
            .IsRequired()
            .HasMaxLength(2048);

        builder.Property(x => x.UploadedAtUtc)
            .IsRequired()
            .HasDefaultValueSql("SYSUTCDATETIME()");

        builder.Property(x => x.Used)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.DriveFolderId)
            .IsRequired();

        builder.HasIndex(x => x.DriveFolderId);

        builder.HasOne(x => x.DriveFolder)
            .WithMany(x => x.Files)
            .HasForeignKey(x => x.DriveFolderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
