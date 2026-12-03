using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignmentSubmissionDriveFolderForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "FolderId",
                table: "AssignmentSubmissions",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_DriveFolders_DriveFolderId",
                table: "DriveFolders",
                column: "DriveFolderId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_FolderId",
                table: "AssignmentSubmissions",
                column: "FolderId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AssignmentSubmissions_DriveFolders_FolderId",
                table: "AssignmentSubmissions",
                column: "FolderId",
                principalTable: "DriveFolders",
                principalColumn: "DriveFolderId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AssignmentSubmissions_DriveFolders_FolderId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_DriveFolders_DriveFolderId",
                table: "DriveFolders");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_FolderId",
                table: "AssignmentSubmissions");

            migrationBuilder.AlterColumn<string>(
                name: "FolderId",
                table: "AssignmentSubmissions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256);
        }
    }
}
