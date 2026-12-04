using Ruoyu.Study.LoginQuotes;
using Microsoft.EntityFrameworkCore;
using TeacherWebApi.Database.Entity;

namespace TeacherWebApi.Database;

public class TeacherDbContext : DbContext
{
    public TeacherDbContext(DbContextOptions<TeacherDbContext> options) : base(options)
    {
    }

    public DbSet<TeacherAccount> TeacherAccounts => Set<TeacherAccount>();
    public DbSet<TeacherSubject> TeacherSubjects => Set<TeacherSubject>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // The sign-in page's rotation pool of motivational lines (ADR-0030 consequences).
        modelBuilder.AddLoginQuotes();

        modelBuilder.Entity<TeacherAccount>(entity =>
        {
            entity.ToTable("teacher_accounts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.UserId).HasColumnName("user_id").IsConcurrencyToken();
            entity.Property(e => e.StudentPortalEnabled).HasColumnName("student_portal_enabled").HasDefaultValue(false);
            entity.Property(e => e.Phone).HasColumnName("phone");
            entity.Property(e => e.Username).HasColumnName("username");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => e.Phone).IsUnique();
            entity.HasIndex(e => e.UserId).IsUnique().HasFilter("user_id IS NOT NULL");

            entity.HasMany(e => e.Subjects)
                  .WithOne(s => s.Teacher)
                  .HasForeignKey(s => s.TeacherId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeacherSubject>(entity =>
        {
            entity.ToTable("teacher_subjects");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.Subject).HasColumnName("subject");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => new { e.TeacherId, e.Subject }).IsUnique();
        });
    }
}
