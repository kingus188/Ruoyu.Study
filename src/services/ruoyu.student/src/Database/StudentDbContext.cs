using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Database;

public class StudentDbContext : DbContext
{
    public StudentDbContext(DbContextOptions<StudentDbContext> options) : base(options)
    {
    }

    public DbSet<StudentProfileEntity> StudentProfiles { get; set; } = null!;
    public DbSet<StudentUserMappingEntity> StudentUserMappings { get; set; } = null!;
    public DbSet<StudentOpenSubjectEntity> StudentOpenSubjects { get; set; } = null!;
    public DbSet<ImageUploadRecordEntity> ImageUploadRecords { get; set; } = null!;
    public DbSet<ImageFingerprintEntity> ImageFingerprints { get; set; } = null!;
    public DbSet<UploadRecordRemovalTombstoneEntity> UploadRecordRemovalTombstones { get; set; } = null!;
    public DbSet<ReturnedRecordOperationEntity> ReturnedRecordOperations { get; set; } = null!;

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        // Only a successful provider save exposes RETURNING values to callers.
        // Detached entries (including discarded failed writes) cannot leak into a later save.
        foreach (var entry in ChangeTracker.Entries<ImageUploadRecordEntity>())
        {
            var entity = entry.Entity;
            if (entity.PendingModel is not { } model) continue;
            model.ContentRevision = entity.ContentRevision;
            model.Version = entity.Version;
            entity.PendingModel = null;
        }
        return count;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StudentProfileEntity>(entity =>
        {
            entity.HasIndex(e => e.Name);
        });

        modelBuilder.Entity<StudentUserMappingEntity>(entity =>
        {
            entity.HasKey(e => new { e.StudentId, e.UserId });
            entity.HasIndex(e => e.UserId);
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });



        modelBuilder.Entity<StudentOpenSubjectEntity>(entity =>
        {
            entity.HasIndex(e => new { e.StudentId, e.Subject }).IsUnique();
            entity.HasIndex(e => new { e.StudentId, e.OpenStartDate, e.OpenEndDate });
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ImageUploadRecordEntity>(entity =>
        {
            entity.HasIndex(e => e.StudentId);
            entity.HasIndex(e => new { e.StudentId, e.Status });
            entity.HasIndex(e => new { e.Status, e.CreatedAt });
            entity.HasIndex(e => new { e.Status, e.CreatedAt, e.Id });
            entity.Property(e => e.Version).IsConcurrencyToken();
            var revision = entity.Property(e => e.ContentRevision)
                .HasDefaultValueSql("gen_random_uuid()").ValueGeneratedOnAddOrUpdate();
            revision.Metadata.SetBeforeSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Ignore);
            revision.Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Ignore);
        });

        modelBuilder.Entity<ImageFingerprintEntity>(entity =>
        {
            entity.HasIndex(e => new { e.Hash, e.StudentId });
            entity.HasIndex(e => e.UploadRecordId);
            entity.HasOne(e => e.UploadRecord)
                  .WithMany()
                  .HasForeignKey(e => e.UploadRecordId)
                  .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
