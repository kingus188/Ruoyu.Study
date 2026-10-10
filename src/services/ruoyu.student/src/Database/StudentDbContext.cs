using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Database;

public class StudentDbContext : DbContext
{
    internal DbContextOptions<StudentDbContext> ContextOptions { get; }

    public StudentDbContext(DbContextOptions<StudentDbContext> options) : base(options)
    {
        ContextOptions = options;
    }

    public DbSet<SourceHandoffReceiptEntity> SourceHandoffReceipts => Set<SourceHandoffReceiptEntity>();
    public DbSet<UploadSourceSnapshotEntity> UploadSourceSnapshots { get; set; } = null!;
    public DbSet<StudentProfileEntity> StudentProfiles { get; set; } = null!;
    public DbSet<StudentUserMappingEntity> StudentUserMappings { get; set; } = null!;
    public DbSet<StudentOpenSubjectEntity> StudentOpenSubjects { get; set; } = null!;
    public DbSet<ImageUploadRecordEntity> ImageUploadRecords { get; set; } = null!;
    public DbSet<ImageFingerprintEntity> ImageFingerprints { get; set; } = null!;
    public DbSet<UploadRecordRemovalTombstoneEntity> UploadRecordRemovalTombstones { get; set; } = null!;
    public DbSet<ReturnedRecordOperationEntity> ReturnedRecordOperations { get; set; } = null!;
    public DbSet<MemoryCardEntity> MemoryCards => Set<MemoryCardEntity>();
    public DbSet<MemoryReviewLogEntity> MemoryReviewLogs => Set<MemoryReviewLogEntity>();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        int count;
        try { count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false); }
        catch (DbUpdateException error) when (TouchesMemoryCard(error) && IsMemoryCardWriteConflict(error))
        {
            // Concurrent reviews of the same card: optimistic version check failed
            // or two first ratings raced on the composite primary key.
            ChangeTracker.Clear();
            throw new Ruoyu.Study.Student.Domain.Services.MemoryCardConflictException();
        }
        catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException { SqlState: "P0001", MessageText: "source_frozen" })
        {
            ChangeTracker.Clear();
            throw new Ruoyu.Study.Student.Domain.Services.SourceFrozenException();
        }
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
        Ruoyu.Study.Common.StorageReferences.StorageReferenceSchema.Configure(modelBuilder);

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

        modelBuilder.Entity<UploadSourceSnapshotEntity>(entity =>
        {
            entity.HasIndex(e => new { e.SourceUploadId, e.ContentRevision }).IsUnique()
                .HasDatabaseName("uq_upload_source_snapshot_source_revision");

        });

        modelBuilder.Entity<SourceHandoffReceiptEntity>(entity =>
        {
            entity.HasKey(e => e.ReceiptId); entity.Property(e => e.ReceiptId).ValueGeneratedNever();
            entity.HasIndex(e => e.SnapshotId).IsUnique();
            entity.HasIndex(e => new { e.SourceUploadId, e.ContentRevision }).IsUnique();
            entity.HasIndex(e => e.OperationId).IsUnique();
            entity.HasOne<UploadSourceSnapshotEntity>().WithMany().HasForeignKey(e => e.SnapshotId).OnDelete(DeleteBehavior.Restrict);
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

        modelBuilder.Entity<MemoryCardEntity>(entity =>
        {
            entity.HasKey(e => new { e.StudentId, e.WordKey, e.MeaningKey });
            entity.HasIndex(e => new { e.StudentId, e.DueAt });
            entity.Property(e => e.State).HasColumnType("smallint");
            entity.Property(e => e.Version).IsConcurrencyToken();
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MemoryReviewLogEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Rating).HasColumnType("smallint");
            entity.HasIndex(e => new { e.StudentId, e.WordKey, e.MeaningKey });
            entity.HasOne<MemoryCardEntity>()
                  .WithMany()
                  .HasForeignKey(e => new { e.StudentId, e.WordKey, e.MeaningKey })
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static bool TouchesMemoryCard(DbUpdateException error) =>
        error.Entries.Any(entry => entry.Metadata.ClrType == typeof(MemoryCardEntity));

    private static bool IsMemoryCardWriteConflict(DbUpdateException error) =>
        error is DbUpdateConcurrencyException ||
        error.InnerException is Npgsql.PostgresException { SqlState: "23505" };
}
