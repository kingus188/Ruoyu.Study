using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TeacherWebApi.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentPortalAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "student_portal_enabled",
                table: "teacher_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "student_portal_enabled",
                table: "teacher_accounts");
        }
    }
}
