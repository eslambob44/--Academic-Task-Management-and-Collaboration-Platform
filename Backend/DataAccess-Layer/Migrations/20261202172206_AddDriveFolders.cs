using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddDriveFolders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_Files_FileId",
                table: "Assignments");

            migrationBuilder.RenameColumn(
                name: "FileId",
                table: "Assignments",
                newName: "DriveFolderId");

            migrationBuilder.RenameIndex(
                name: "IX_Assignments_FileId",
                table: "Assignments",
                newName: "IX_Assignments_DriveFolderId");

            migrationBuilder.AddColumn<long>(
                name: "DriveFolderId",
                table: "Files",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "Used",
                table: "Files",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "Assignments",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.CreateTable(
                name: "DriveFolders",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UploadId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DriveFolderId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EnrolledSubjectId = table.Column<long>(type: "bigint", nullable: false),
                    Purpose = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    IsUsed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriveFolders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DriveFolders_EnrolledSubjects_EnrolledSubjectId",
                        column: x => x.EnrolledSubjectId,
                        principalTable: "EnrolledSubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Files_DriveFolderId",
                table: "Files",
                column: "DriveFolderId");

            migrationBuilder.CreateIndex(
                name: "IX_DriveFolders_DriveFolderId",
                table: "DriveFolders",
                column: "DriveFolderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DriveFolders_EnrolledSubjectId",
                table: "DriveFolders",
                column: "EnrolledSubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_DriveFolders_IsUsed_CreatedAtUtc",
                table: "DriveFolders",
                columns: new[] { "IsUsed", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DriveFolders_UploadId",
                table: "DriveFolders",
                column: "UploadId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_DriveFolders_DriveFolderId",
                table: "Assignments",
                column: "DriveFolderId",
                principalTable: "DriveFolders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Files_DriveFolders_DriveFolderId",
                table: "Files",
                column: "DriveFolderId",
                principalTable: "DriveFolders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_DriveFolders_DriveFolderId",
                table: "Assignments");

            migrationBuilder.DropForeignKey(
                name: "FK_Files_DriveFolders_DriveFolderId",
                table: "Files");

            migrationBuilder.DropTable(
                name: "DriveFolders");

            migrationBuilder.DropIndex(
                name: "IX_Files_DriveFolderId",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "DriveFolderId",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "Used",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "Assignments");

            migrationBuilder.RenameColumn(
                name: "DriveFolderId",
                table: "Assignments",
                newName: "FileId");

            migrationBuilder.RenameIndex(
                name: "IX_Assignments_DriveFolderId",
                table: "Assignments",
                newName: "IX_Assignments_FileId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_Files_FileId",
                table: "Assignments",
                column: "FileId",
                principalTable: "Files",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
