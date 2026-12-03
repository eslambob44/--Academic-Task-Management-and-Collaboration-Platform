using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class RekeySubjectMembersToEnrolledSubjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SubjectDoctorMembers_Subjects_SubjectId",
                table: "SubjectDoctorMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_SubjectLeaders_Subjects_SubjectId",
                table: "SubjectLeaders");

            migrationBuilder.RenameColumn(
                name: "SubjectId",
                table: "SubjectLeaders",
                newName: "EnrolledSubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectLeaders_SubjectId_StudentId",
                table: "SubjectLeaders",
                newName: "IX_SubjectLeaders_EnrolledSubjectId_StudentId");

            migrationBuilder.RenameColumn(
                name: "SubjectId",
                table: "SubjectDoctorMembers",
                newName: "EnrolledSubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectDoctorMembers_SubjectId_DoctorId",
                table: "SubjectDoctorMembers",
                newName: "IX_SubjectDoctorMembers_EnrolledSubjectId_DoctorId");

            // Map existing members from Subjects.Id to EnrolledSubjects.Id (1:1 on EnrolledSubjects.SubjectId).
            migrationBuilder.Sql(
                "UPDATE SubjectDoctorMembers SET EnrolledSubjectId = " +
                "(SELECT TOP 1 e.Id FROM EnrolledSubjects e WHERE e.SubjectId = SubjectDoctorMembers.EnrolledSubjectId) " +
                "WHERE EXISTS (SELECT 1 FROM EnrolledSubjects e WHERE e.SubjectId = SubjectDoctorMembers.EnrolledSubjectId);");

            migrationBuilder.Sql(
                "UPDATE SubjectLeaders SET EnrolledSubjectId = " +
                "(SELECT TOP 1 e.Id FROM EnrolledSubjects e WHERE e.SubjectId = SubjectLeaders.EnrolledSubjectId) " +
                "WHERE EXISTS (SELECT 1 FROM EnrolledSubjects e WHERE e.SubjectId = SubjectLeaders.EnrolledSubjectId);");

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectDoctorMembers_EnrolledSubjects_EnrolledSubjectId",
                table: "SubjectDoctorMembers",
                column: "EnrolledSubjectId",
                principalTable: "EnrolledSubjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectLeaders_EnrolledSubjects_EnrolledSubjectId",
                table: "SubjectLeaders",
                column: "EnrolledSubjectId",
                principalTable: "EnrolledSubjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SubjectDoctorMembers_EnrolledSubjects_EnrolledSubjectId",
                table: "SubjectDoctorMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_SubjectLeaders_EnrolledSubjects_EnrolledSubjectId",
                table: "SubjectLeaders");

            // Map back from EnrolledSubjects.Id to Subjects.Id (1:1 on EnrolledSubjects.SubjectId).
            migrationBuilder.Sql(
                "UPDATE SubjectLeaders SET EnrolledSubjectId = " +
                "(SELECT TOP 1 e.SubjectId FROM EnrolledSubjects e WHERE e.Id = SubjectLeaders.EnrolledSubjectId);");

            migrationBuilder.Sql(
                "UPDATE SubjectDoctorMembers SET EnrolledSubjectId = " +
                "(SELECT TOP 1 e.SubjectId FROM EnrolledSubjects e WHERE e.Id = SubjectDoctorMembers.EnrolledSubjectId);");

            migrationBuilder.RenameColumn(
                name: "EnrolledSubjectId",
                table: "SubjectLeaders",
                newName: "SubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectLeaders_EnrolledSubjectId_StudentId",
                table: "SubjectLeaders",
                newName: "IX_SubjectLeaders_SubjectId_StudentId");

            migrationBuilder.RenameColumn(
                name: "EnrolledSubjectId",
                table: "SubjectDoctorMembers",
                newName: "SubjectId");

            migrationBuilder.RenameIndex(
                name: "IX_SubjectDoctorMembers_EnrolledSubjectId_DoctorId",
                table: "SubjectDoctorMembers",
                newName: "IX_SubjectDoctorMembers_SubjectId_DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectDoctorMembers_Subjects_SubjectId",
                table: "SubjectDoctorMembers",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SubjectLeaders_Subjects_SubjectId",
                table: "SubjectLeaders",
                column: "SubjectId",
                principalTable: "Subjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
