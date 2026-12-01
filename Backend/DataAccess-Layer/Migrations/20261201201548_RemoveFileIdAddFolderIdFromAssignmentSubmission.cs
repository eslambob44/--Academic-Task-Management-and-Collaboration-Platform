using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class RemoveFileIdAddFolderIdFromAssignmentSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AssignmentSubmissions_Files_FileId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_FileId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "FileId",
                table: "AssignmentSubmissions");

            migrationBuilder.AddColumn<string>(
                name: "FolderId",
                table: "AssignmentSubmissions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "AssignmentSubmissions");

            migrationBuilder.AddColumn<long>(
                name: "FileId",
                table: "AssignmentSubmissions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_FileId",
                table: "AssignmentSubmissions",
                column: "FileId");

            migrationBuilder.AddForeignKey(
                name: "FK_AssignmentSubmissions_Files_FileId",
                table: "AssignmentSubmissions",
                column: "FileId",
                principalTable: "Files",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
