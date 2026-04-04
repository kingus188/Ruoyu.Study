using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.QuestionBank.Database.Entity;

namespace Ruoyu.Study.QuestionBank.Database;

public class QuestionBankDbContext : DbContext
{
    public QuestionBankDbContext(DbContextOptions<QuestionBankDbContext> options) : base(options)
    {
    }

    public DbSet<Knowledge> Knowledges { get; set; } = null!;
    public DbSet<Question> Questions { get; set; } = null!;
    public DbSet<Mistake> Mistakes { get; set; } = null!;
    public DbSet<QuestionKnowledge> QuestionKnowledges { get; set; } = null!;
    public DbSet<ProcessLog> ProcessLogs { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Knowledge 配置
        modelBuilder.Entity<Knowledge>(entity =>
        {
            entity.HasIndex(e => new { e.Subject, e.Grade, e.Name }).IsUnique();
            entity.HasIndex(e => new { e.Subject, e.Grade });
            entity.HasIndex(e => e.ParentId);

            entity.HasOne(e => e.Parent)
                  .WithMany(e => e.Children)
                  .HasForeignKey(e => e.ParentId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Question 配置
        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasIndex(e => new { e.Subject, e.Grade });
            entity.HasIndex(e => new { e.Subject, e.Grade, e.Level });
            entity.HasIndex(e => new { e.Subject, e.Grade, e.Type });
            entity.HasIndex(e => e.MistakeId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.UserId);
        });

        // Mistake 配置
        modelBuilder.Entity<Mistake>(entity =>
        {
            entity.HasIndex(e => e.StudentId);
            entity.HasIndex(e => new { e.StudentId, e.Subject, e.Grade, e.IsArchived });
            entity.HasIndex(e => e.Type);
            entity.HasIndex(e => e.IsArchived);
            entity.HasIndex(e => e.Date);
            entity.HasIndex(e => e.CreatedAt);
        });

        // QuestionKnowledge 配置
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

        // ProcessLog 配置
        modelBuilder.Entity<ProcessLog>(entity =>
        {
            entity.HasIndex(e => new { e.MistakeId, e.CreatedAt });
            entity.HasIndex(e => e.CreatedAt);

            entity.HasOne(e => e.Mistake)
                  .WithMany()
                  .HasForeignKey(e => e.MistakeId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
