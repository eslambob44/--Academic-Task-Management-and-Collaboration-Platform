using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddAiGrading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AiGradedAtUtc",
                table: "AssignmentSubmissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AiGradingRequestId",
                table: "AssignmentSubmissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "AiAnswerFileId",
                table: "Assignments",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiInstructions",
                table: "Assignments",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiGradingSessions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignmentId = table.Column<long>(type: "bigint", nullable: false),
                    DoctorId = table.Column<long>(type: "bigint", nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalSubmissions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    GradedCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiGradingSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiGradingSessions_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AiGradingSessions_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentSubmissions_AiGradingRequestId",
                table: "AssignmentSubmissions",
                column: "AiGradingRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_AiAnswerFileId",
                table: "Assignments",
                column: "AiAnswerFileId");

            migrationBuilder.CreateIndex(
                name: "IX_AiGradingSessions_AssignmentId_Status",
                table: "AiGradingSessions",
                columns: new[] { "AssignmentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AiGradingSessions_DoctorId",
                table: "AiGradingSessions",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_AiGradingSessions_RequestId",
                table: "AiGradingSessions",
                column: "RequestId");

            // Filtered unique index for concurrency lock: only one Pending/Running session per assignment
            migrationBuilder.Sql(@"
                CREATE UNIQUE INDEX UX_AiGradingSessions_ActiveAssignment
                ON AiGradingSessions (AssignmentId)
                WHERE Status IN (0, 1); -- Pending = 0, Running = 1
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_Files_AiAnswerFileId",
                table: "Assignments",
                column: "AiAnswerFileId",
                principalTable: "Files",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS UX_AiGradingSessions_ActiveAssignment ON AiGradingSessions;");

            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_Files_AiAnswerFileId",
                table: "Assignments");

            migrationBuilder.DropTable(
                name: "AiGradingSessions");

            migrationBuilder.DropIndex(
                name: "IX_AssignmentSubmissions_AiGradingRequestId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_AiAnswerFileId",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "AiGradedAtUtc",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "AiGradingRequestId",
                table: "AssignmentSubmissions");

            migrationBuilder.DropColumn(
                name: "AiAnswerFileId",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "AiInstructions",
                table: "Assignments");
        }
    }
}
