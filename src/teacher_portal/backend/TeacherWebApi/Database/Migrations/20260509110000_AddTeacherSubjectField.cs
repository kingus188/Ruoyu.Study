using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TeacherWebApi.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherSubjectField : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "subject",
                table: "teacher_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "subject",
                table: "teacher_accounts");
        }
    }
}
