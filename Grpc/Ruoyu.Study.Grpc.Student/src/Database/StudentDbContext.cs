using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Database;

public class StudentDbContext : DbContext
{
    public StudentDbContext(DbContextOptions<StudentDbContext> options) : base(options)
    {
    }

    public DbSet<StudentProfileEntity> StudentProfiles { get; set; } = null!;
    public DbSet<StudentVocabularyEntity> StudentVocabularies { get; set; } = null!;
    public DbSet<CheckInEntity> CheckIns { get; set; } = null!;
    public DbSet<CheckInItemEntity> CheckInItems { get; set; } = null!;
    public DbSet<VocabularyDailyStatEntity> VocabularyDailyStats { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StudentProfileEntity>(entity =>
        {
            entity.HasIndex(e => e.Name);
        });

        modelBuilder.Entity<StudentVocabularyEntity>(entity =>
        {
            entity.HasIndex(e => new { e.StudentId, e.BookId, e.WordId }).IsUnique();
            entity.HasIndex(e => new { e.StudentId, e.BookId, e.NextReview });
        });

        modelBuilder.Entity<CheckInEntity>(entity =>
        {
            entity.HasIndex(e => new { e.StudentId, e.Date }).IsUnique();
            entity.HasOne<CheckInItemEntity>()
                  .WithOne()
                  .HasForeignKey<CheckInItemEntity>(d => d.CheckInId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CheckInItemEntity>(entity =>
        {
            entity.HasIndex(e => e.CheckInId);
        });

        modelBuilder.Entity<VocabularyDailyStatEntity>(entity =>
        {
            entity.HasIndex(e => new { e.StudentId, e.BookId, e.Date }).IsUnique();
        });
    }
}
