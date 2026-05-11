using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TeacherWebApi.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherSubjectsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "subject",
                table: "teacher_accounts");

            migrationBuilder.CreateTable(
                name: "teacher_subjects",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    teacher_id = table.Column<long>(type: "bigint", nullable: false),
                    subject = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teacher_subjects", x => x.id);
                    table.ForeignKey(
                        name: "FK_teacher_subjects_teacher_accounts_teacher_id",
                        column: x => x.teacher_id,
                        principalTable: "teacher_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_teacher_subjects_teacher_id_subject",
                table: "teacher_subjects",
                columns: new[] { "teacher_id", "subject" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "teacher_subjects");

            migrationBuilder.AddColumn<int>(
                name: "subject",
                table: "teacher_accounts",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
