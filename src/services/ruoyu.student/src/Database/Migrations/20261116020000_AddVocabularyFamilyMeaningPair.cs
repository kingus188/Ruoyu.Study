using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ruoyu.Study.Student.Database.Migrations;

[DbContext(typeof(StudentDbContext))]
[Migration("20261116020000_AddVocabularyFamilyMeaningPair")]
public sealed class AddVocabularyFamilyMeaningPair : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("family_relation_id", "vocab_notebook_item", type: "text", nullable: true);
        migrationBuilder.AddColumn<string>("family_source_meaning_id", "vocab_notebook_item", type: "text", nullable: true);
        migrationBuilder.AddColumn<string>("family_source_book_id", "vocab_notebook_item", type: "text", nullable: true);
        migrationBuilder.AddCheckConstraint("CK_vocab_notebook_item_family_meaning_pair", "vocab_notebook_item",
            VocabularyLinkedReviewSchema.NotebookMeaningPair);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_vocab_notebook_item_family_meaning_pair", "vocab_notebook_item");
        migrationBuilder.DropColumn("family_relation_id", "vocab_notebook_item");
        migrationBuilder.DropColumn("family_source_meaning_id", "vocab_notebook_item");
        migrationBuilder.DropColumn("family_source_book_id", "vocab_notebook_item");
    }
}
