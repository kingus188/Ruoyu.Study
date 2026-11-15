using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.Student.Database.Migrations;

[DbContext(typeof(StudentDbContext))]
[Migration("20261115000000_AddVocabularyNotebookFamily")]
public sealed class AddVocabularyNotebookFamily : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(VocabularyNotebookFamilySchema.Sql);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(VocabularyNotebookFamilySchema.Down);
}
