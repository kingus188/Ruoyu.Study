using Microsoft.EntityFrameworkCore;
using AssistantWebApi.Database.Entity;

namespace AssistantWebApi.Database;

public class AssistantDbContext : DbContext
{
    public AssistantDbContext(DbContextOptions<AssistantDbContext> options) : base(options)
    {
    }

    public DbSet<AssistantAccount> AssistantAccounts => Set<AssistantAccount>();
    public DbSet<AssistantSubject> AssistantSubjects => Set<AssistantSubject>();
    public DbSet<AssistantStudent> AssistantStudents => Set<AssistantStudent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AssistantAccount>(entity =>
        {
            entity.ToTable("assistant_accounts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Phone).HasColumnName("phone");
            entity.Property(e => e.Username).HasColumnName("username");
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => e.Phone).IsUnique();
            entity.HasIndex(e => e.UserId).IsUnique().HasFilter("user_id IS NOT NULL");

            entity.HasMany(e => e.Subjects)
                  .WithOne(s => s.Assistant)
                  .HasForeignKey(s => s.AssistantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AssistantSubject>(entity =>
        {
            entity.ToTable("assistant_subjects");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.AssistantId).HasColumnName("assistant_id");
            entity.Property(e => e.Subject).HasColumnName("subject");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => new { e.AssistantId, e.Subject }).IsUnique();
        });

        modelBuilder.Entity<AssistantStudent>(entity =>
        {
            entity.ToTable("assistant_students");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
            entity.Property(e => e.AssistantId).HasColumnName("assistant_id");
            entity.Property(e => e.StudentId).HasColumnName("student_id").HasColumnType("varchar(36)");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasIndex(e => new { e.AssistantId, e.StudentId }).IsUnique();

            entity.HasOne(e => e.Assistant)
                  .WithMany()
                  .HasForeignKey(e => e.AssistantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
