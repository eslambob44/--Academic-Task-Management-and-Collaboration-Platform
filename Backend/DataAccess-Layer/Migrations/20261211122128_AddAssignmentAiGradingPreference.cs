using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignmentAiGradingPreference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssignmentAiGradingJobs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssignmentId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    SubmissionGradesCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentAiGradingJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignmentAiGradingJobs_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssignmentAiGradingPreferences",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssignmentId = table.Column<long>(type: "bigint", nullable: false),
                    DoctorInstructions = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    ModelAnswerFileId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssignmentAiGradingPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssignmentAiGradingPreferences_Assignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AssignmentAiGradingPreferences_Files_ModelAnswerFileId",
                        column: x => x.ModelAnswerFileId,
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentAiGradingJobs_AssignmentId",
                table: "AssignmentAiGradingJobs",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentAiGradingJobs_Status",
                table: "AssignmentAiGradingJobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentAiGradingPreferences_AssignmentId",
                table: "AssignmentAiGradingPreferences",
                column: "AssignmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssignmentAiGradingPreferences_ModelAnswerFileId",
                table: "AssignmentAiGradingPreferences",
                column: "ModelAnswerFileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssignmentAiGradingJobs");

            migrationBuilder.DropTable(
                name: "AssignmentAiGradingPreferences");
        }
    }
}
