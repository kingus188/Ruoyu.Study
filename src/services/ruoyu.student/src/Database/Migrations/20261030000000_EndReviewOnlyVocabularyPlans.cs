using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.Student.Database.Migrations;

[DbContext(typeof(StudentDbContext))]
[Migration("20261030000000_EndReviewOnlyVocabularyPlans")]
public sealed class EndReviewOnlyVocabularyPlans : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(VocabularyReviewOnlyRetirementSchema.Sql);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(VocabularyReviewOnlyRetirementSchema.Down);
}
