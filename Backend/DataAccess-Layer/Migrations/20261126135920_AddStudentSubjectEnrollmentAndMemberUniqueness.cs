using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentSubjectEnrollmentAndMemberUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SubjectLeaders_SubjectId",
                table: "SubjectLeaders");

            migrationBuilder.DropIndex(
                name: "IX_SubjectDoctorMembers_SubjectId",
                table: "SubjectDoctorMembers");

            migrationBuilder.CreateTable(
                name: "studentSubjectEnrollment",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubjectOwnerId = table.Column<long>(type: "bigint", nullable: false),
                    StudentId = table.Column<long>(type: "bigint", nullable: false),
                    IsAccepted = table.Column<bool>(type: "bit", nullable: false),
                    DoctorAcceptedId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_studentSubjectEnrollment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_studentSubjectEnrollment_Doctors_DoctorAcceptedId",
                        column: x => x.DoctorAcceptedId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_studentSubjectEnrollment_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_studentSubjectEnrollment_SubjectOwners_SubjectOwnerId",
                        column: x => x.SubjectOwnerId,
                        principalTable: "SubjectOwners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectLeaders_SubjectId_StudentId",
                table: "SubjectLeaders",
                columns: new[] { "SubjectId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectDoctorMembers_SubjectId_DoctorId",
                table: "SubjectDoctorMembers",
                columns: new[] { "SubjectId", "DoctorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_studentSubjectEnrollment_DoctorAcceptedId",
                table: "studentSubjectEnrollment",
                column: "DoctorAcceptedId");

            migrationBuilder.CreateIndex(
                name: "IX_studentSubjectEnrollment_StudentId",
                table: "studentSubjectEnrollment",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_studentSubjectEnrollment_SubjectOwnerId_StudentId",
                table: "studentSubjectEnrollment",
                columns: new[] { "SubjectOwnerId", "StudentId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "studentSubjectEnrollment");

            migrationBuilder.DropIndex(
                name: "IX_SubjectLeaders_SubjectId_StudentId",
                table: "SubjectLeaders");

            migrationBuilder.DropIndex(
                name: "IX_SubjectDoctorMembers_SubjectId_DoctorId",
                table: "SubjectDoctorMembers");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectLeaders_SubjectId",
                table: "SubjectLeaders",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectDoctorMembers_SubjectId",
                table: "SubjectDoctorMembers",
                column: "SubjectId");
        }
    }
}
