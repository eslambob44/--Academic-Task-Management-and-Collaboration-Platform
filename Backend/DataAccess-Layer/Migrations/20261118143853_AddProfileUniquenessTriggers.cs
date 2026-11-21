using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileUniquenessTriggers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE TRIGGER TR_Students_OneProfilePerUser
ON dbo.Students
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted AS i
        WHERE EXISTS (SELECT 1 FROM dbo.Doctors AS d WHERE d.UserId = i.UserId)
           OR EXISTS (SELECT 1 FROM dbo.Admins AS a WHERE a.UserId = i.UserId))
    BEGIN
        ;THROW 50001, 'A user can have exactly one profile: Student, Doctor or Admin.', 1;
    END
END;");

            migrationBuilder.Sql(@"
CREATE TRIGGER TR_Doctors_OneProfilePerUser
ON dbo.Doctors
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted AS i
        WHERE EXISTS (SELECT 1 FROM dbo.Students AS s WHERE s.UserId = i.UserId)
           OR EXISTS (SELECT 1 FROM dbo.Admins AS a WHERE a.UserId = i.UserId))
    BEGIN
        ;THROW 50002, 'A user can have exactly one profile: Student, Doctor or Admin.', 1;
    END
END;");

            migrationBuilder.Sql(@"
CREATE TRIGGER TR_Admins_OneProfilePerUser
ON dbo.Admins
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted AS i
        WHERE EXISTS (SELECT 1 FROM dbo.Students AS s WHERE s.UserId = i.UserId)
           OR EXISTS (SELECT 1 FROM dbo.Doctors AS d WHERE d.UserId = i.UserId))
    BEGIN
        ;THROW 50003, 'A user can have exactly one profile: Student, Doctor or Admin.', 1;
    END
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_Admins_OneProfilePerUser;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_Doctors_OneProfilePerUser;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_Students_OneProfilePerUser;");
        }
    }
}
