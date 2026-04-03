using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Library.Infra.Database.Entity;

namespace Ruoyu.Study.Library.Infra.Database;

public class QuestionDbContext : DbContext
{
    private readonly int _subject;
    private readonly int _grade;

    public QuestionDbContext(DbContextOptions<QuestionDbContext> options) : base(options)
    {
    }

    public QuestionDbContext(int subject, int grade, DbContextOptions<QuestionDbContext> options) : base(options)
    {
        _subject = subject;
        _grade = grade;
    }

    public DbSet<Question> Questions { get; set; } = null!;
    public DbSet<QuestionKnowledge> QuestionKnowledges { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasIndex(e => new { e.Subject, e.Grade });
            entity.HasIndex(e => e.MistakeId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.Level);
            entity.HasIndex(e => e.Type);
        });

        modelBuilder.Entity<QuestionKnowledge>(entity =>
        {
            entity.HasIndex(e => new { e.QuestionId, e.KnowledgeId }).IsUnique();
            entity.HasIndex(e => e.KnowledgeId);

            entity.HasOne(e => e.Question)
                  .WithMany(q => q.QuestionKnowledges)
                  .HasForeignKey(e => e.QuestionId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Knowledge)
                  .WithMany(k => k.QuestionKnowledges)
                  .HasForeignKey(e => e.KnowledgeId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
