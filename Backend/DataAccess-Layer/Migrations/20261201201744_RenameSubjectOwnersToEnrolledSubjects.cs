using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class RenameSubjectOwnersToEnrolledSubjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_SubjectOwners_SubjectOwnerId",
                table: "Assignments");

            migrationBuilder.DropForeignKey(
                name: "FK_studentSubjectEnrollment_SubjectOwners_SubjectOwnerId",
                table: "studentSubjectEnrollment");

            migrationBuilder.DropForeignKey(
                name: "FK_SubjectOwners_Doctors_DoctorId",
                table: "SubjectOwners");

            migrationBuilder.DropForeignKey(
                name: "FK_SubjectOwners_Subjects_SubjectId",
                table: "SubjectOwners");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SubjectOwners",
                table: "SubjectOwners");

            migrationBuilder.RenameTable(
                name: "SubjectOwners",
                newName: "EnrolledSubjects");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectOwners_SubjectId",
                table: "EnrolledSubjects",
                newName: "IX_EnrolledSubjects_SubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectOwners_DoctorId",
                table: "EnrolledSubjects",
                newName: "IX_EnrolledSubjects_DoctorId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EnrolledSubjects",
                table: "EnrolledSubjects",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_EnrolledSubjects_SubjectOwnerId",
                table: "Assignments",
                column: "SubjectOwnerId",
                principalTable: "EnrolledSubjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EnrolledSubjects_Doctors_DoctorId",
                table: "EnrolledSubjects",
                column: "DoctorId",
                principalTable: "Doctors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EnrolledSubjects_Subjects_SubjectId",
                table: "EnrolledSubjects",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_studentSubjectEnrollment_EnrolledSubjects_SubjectOwnerId",
                table: "studentSubjectEnrollment",
                column: "SubjectOwnerId",
                principalTable: "EnrolledSubjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_EnrolledSubjects_SubjectOwnerId",
                table: "Assignments");

            migrationBuilder.DropForeignKey(
                name: "FK_EnrolledSubjects_Doctors_DoctorId",
                table: "EnrolledSubjects");

            migrationBuilder.DropForeignKey(
                name: "FK_EnrolledSubjects_Subjects_SubjectId",
                table: "EnrolledSubjects");

            migrationBuilder.DropForeignKey(
                name: "FK_studentSubjectEnrollment_EnrolledSubjects_SubjectOwnerId",
                table: "studentSubjectEnrollment");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EnrolledSubjects",
                table: "EnrolledSubjects");

            migrationBuilder.RenameTable(
                name: "EnrolledSubjects",
                newName: "SubjectOwners");

            migrationBuilder.RenameIndex(
                name: "IX_EnrolledSubjects_SubjectId",
                table: "SubjectOwners",
                newName: "IX_SubjectOwners_SubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_EnrolledSubjects_DoctorId",
                table: "SubjectOwners",
                newName: "IX_SubjectOwners_DoctorId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SubjectOwners",
                table: "SubjectOwners",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_SubjectOwners_SubjectOwnerId",
                table: "Assignments",
                column: "SubjectOwnerId",
                principalTable: "SubjectOwners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_studentSubjectEnrollment_SubjectOwners_SubjectOwnerId",
                table: "studentSubjectEnrollment",
                column: "SubjectOwnerId",
                principalTable: "SubjectOwners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectOwners_Doctors_DoctorId",
                table: "SubjectOwners",
                column: "DoctorId",
                principalTable: "Doctors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectOwners_Subjects_SubjectId",
                table: "SubjectOwners",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
