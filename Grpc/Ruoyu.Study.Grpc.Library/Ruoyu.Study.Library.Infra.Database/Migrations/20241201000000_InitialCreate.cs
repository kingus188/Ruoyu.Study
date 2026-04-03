using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ruoyu.Study.Library.Infra.Database.Migrations
{
    public partial class InitialCreate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "knowledge",
                columns: table => new
                {
                    id = table.Column<string>(type: "TEXT", nullable: false),
                    parent_id = table.Column<string>(type: "TEXT", nullable: true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    description = table.Column<string>(type: "TEXT", nullable: true),
                    created_by = table.Column<string>(type: "TEXT", nullable: true),
                    created_at = table.Column<DateTime>(type: "TEXT", nullable: false),
                    is_referenced = table.Column<bool>(type: "INTEGER", nullable: false),
                    subject = table.Column<int>(type: "INTEGER", nullable: true),
                    grade = table.Column<int>(type: "INTEGER", nullable: true),
                    updated_by = table.Column<string>(type: "TEXT", nullable: true),
                    updated_at = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_knowledge", x => x.id);
                    table.ForeignKey(
                        name: "FK_knowledge_knowledge_parent_id",
                        column: x => x.parent_id,
                        principalTable: "knowledge",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_name",
                table: "knowledge",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_parent_id",
                table: "knowledge",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_grade_subject",
                table: "knowledge",
                columns: new[] { "grade", "subject" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "knowledge");
        }
    }
}
