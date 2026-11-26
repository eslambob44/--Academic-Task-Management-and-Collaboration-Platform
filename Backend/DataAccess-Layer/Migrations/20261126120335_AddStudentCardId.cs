using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess_Layer.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentCardId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Add the column as nullable so existing rows are not rejected.
            migrationBuilder.AddColumn<string>(
                name: "StudentCardId",
                table: "Students",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: true);

            // 2. Backfill every existing student with a random, unique 9-digit id.
            migrationBuilder.Sql(@"
                DECLARE @id BIGINT, @candidate NVARCHAR(9);

                DECLARE student_cursor CURSOR FOR
                    SELECT Id FROM Students WHERE StudentCardId IS NULL;

                OPEN student_cursor;
                FETCH NEXT FROM student_cursor INTO @id;

                WHILE @@FETCH_STATUS = 0
                BEGIN
                    SET @candidate = RIGHT('000000000' + CAST(CAST(RAND() * 1000000000 AS BIGINT) AS NVARCHAR(10)), 9);

                    WHILE EXISTS (SELECT 1 FROM Students WHERE StudentCardId = @candidate)
                        SET @candidate = RIGHT('000000000' + CAST(CAST(RAND() * 1000000000 AS BIGINT) AS NVARCHAR(10)), 9);

                    UPDATE Students SET StudentCardId = @candidate WHERE Id = @id;

                    FETCH NEXT FROM student_cursor INTO @id;
                END

                CLOSE student_cursor;
                DEALLOCATE student_cursor;
            ");

            // 3. Make the column required now that every row has a value.
            migrationBuilder.AlterColumn<string>(
                name: "StudentCardId",
                table: "Students",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldMaxLength: 9,
                oldNullable: true);

            // 4. Enforce uniqueness at the database level.
            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentCardId",
                table: "Students",
                column: "StudentCardId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Students_StudentCardId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "StudentCardId",
                table: "Students");
        }
    }
}
