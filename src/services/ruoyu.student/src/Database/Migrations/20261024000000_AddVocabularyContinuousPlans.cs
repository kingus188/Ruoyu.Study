using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.Student.Database.Migrations;

[DbContext(typeof(StudentDbContext))]
[Migration("20261024000000_AddVocabularyContinuousPlans")]
public sealed class AddVocabularyContinuousPlans : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(VocabularyContinuousPlanSchema.Sql);
        migrationBuilder.Sql(VocabularyContinuousPlanSchema.ReactivateSql);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(VocabularyContinuousPlanSchema.Down);
}
