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
    public DbSet<VocabPlanEntity> VocabPlans => Set<VocabPlanEntity>();
    public DbSet<VocabPlanChangeEntity> VocabPlanChanges => Set<VocabPlanChangeEntity>();
    public DbSet<VocabPlanDayEntity> VocabPlanDays => Set<VocabPlanDayEntity>();
    public DbSet<VocabIssuedQuestionEntity> VocabIssuedQuestions => Set<VocabIssuedQuestionEntity>();
    public DbSet<VocabAttemptEntity> VocabAttempts => Set<VocabAttemptEntity>();
    public DbSet<TextbookListeningSessionEntity> TextbookListeningSessions => Set<TextbookListeningSessionEntity>();
    public DbSet<VocabNotebookItemEntity> VocabNotebookItems => Set<VocabNotebookItemEntity>();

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
        catch (DbUpdateException error) when (TouchesVocabPlan(error) && IsVocabPlanWriteConflict(error))
        {
            // Concurrent plan writes: optimistic version check failed, or two
            // creations raced on the partial unique index that keeps at most
            // one Active plan per student.
            ChangeTracker.Clear();
            if (error is DbUpdateConcurrencyException)
            {
                throw new Ruoyu.Study.Student.Domain.Services.VocabPlanVersionConflictException();
            }
            throw new Ruoyu.Study.Student.Domain.Services.VocabPlanActiveExistsException();
        }
        catch (DbUpdateException error) when (TouchesVocabPlanDay(error) && IsWriteConflict(error))
        {
            // Concurrent plan-day writes: optimistic version check failed, or
            // two requests raced to materialize the same (plan, local date).
            ChangeTracker.Clear();
            throw new Ruoyu.Study.Student.Domain.Services.VocabPlanDayConflictException();
        }
        catch (DbUpdateException error) when (TouchesVocabAttempt(error) && IsWriteConflict(error))
        {
            // Two concurrent answers to the same question raced on the attempt
            // primary key: the first submission wins, the loser rereads it.
            ChangeTracker.Clear();
            throw new Ruoyu.Study.Student.Domain.Services.VocabAttemptDuplicateException();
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
            entity.Property(e => e.StateBefore).HasColumnType("smallint");
            entity.Property(e => e.StateAfter).HasColumnType("smallint");
            entity.HasIndex(e => new { e.StudentId, e.WordKey, e.MeaningKey });
            entity.HasOne<MemoryCardEntity>()
                  .WithMany()
                  .HasForeignKey(e => new { e.StudentId, e.WordKey, e.MeaningKey })
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabPlanEntity>(entity =>
        {
            // 「每个 student_id 至多一个 Active」由部分唯一索引兜底（status = 1 = Active）。
            entity.HasIndex(e => e.StudentId)
                .IsUnique()
                .HasDatabaseName("IX_vocab_plan_student_id_active")
                .HasFilter("status = 1");
            entity.HasIndex(e => new { e.StudentId, e.Status, e.UpdatedAt });
            entity.Property(e => e.Controller).HasColumnType("smallint");
            entity.Property(e => e.Status).HasColumnType("smallint");
            entity.Property(e => e.Version).IsConcurrencyToken();
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabPlanChangeEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ActorType).HasColumnType("smallint");
            entity.HasIndex(e => new { e.PlanId, e.CreatedAt });
            entity.HasOne(e => e.Plan)
                  .WithMany()
                  .HasForeignKey(e => e.PlanId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TextbookListeningSessionEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.StudentId, e.StartedAt });
            entity.HasIndex(e => e.VisitId);
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabNotebookFamilySourceEntity>(entity =>
        {
            entity.HasKey(source => source.Id);
            entity.HasOne(source => source.NotebookItem).WithMany(item => item.FamilySources)
                .HasForeignKey(source => source.NotebookItemId).OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_vocab_notebook_family_source_item");
            entity.HasIndex(source => new { source.NotebookItemId, source.SourceWordId, source.RelationType,
                source.Direction, source.TargetBookId, source.TargetWordId, source.TargetMeaningId,
                source.SourceBookId, source.SourceMeaningId }).IsUnique().HasDatabaseName("IX_vocab_notebook_family_source_identity");
            entity.ToTable("vocab_notebook_family_source", table =>
            {
                table.HasCheckConstraint("CK_vocab_notebook_family_source_shape", VocabularyNotebookSourcesSchema.Shape);
            });
        });

        modelBuilder.Entity<VocabNotebookItemEntity>(entity =>
        {
            entity.Property(item => item.FamilyOnly).HasDefaultValue(false).HasSentinel(false);
            entity.ToTable("vocab_notebook_item", table =>
            {
                table.HasCheckConstraint("CK_vocab_notebook_item_family", VocabularyLinkedReviewSchema.NotebookLink);
                table.HasCheckConstraint("CK_vocab_notebook_item_family_meaning_pair", VocabularyLinkedReviewSchema.NotebookMeaningPair);
                table.HasCheckConstraint("CK_vocab_notebook_item_location", VocabularyNotebookRejectionSchema.Location);
                table.HasCheckConstraint("CK_vocab_notebook_item_review_comment", VocabularyNotebookRevisionSchema.ReviewComment);
                table.HasCheckConstraint("CK_vocab_notebook_item_original", VocabularyNotebookRevisionSchema.Original);
                table.HasCheckConstraint("CK_vocab_notebook_item_added_by",
                    "(added_by = 1 AND added_by_teacher_id IS NULL) OR (added_by = 2 AND added_by_teacher_id IS NOT NULL)");
            });
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.StudentId, e.WordKey, e.MeaningKey }).IsUnique();
            entity.HasIndex(e => new { e.StudentId, e.AddedAt });
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabPlanDayEntity>(entity =>
        {
            entity.HasKey(e => new { e.PlanId, e.LocalDate });
            entity.Property(e => e.Version).IsConcurrencyToken();
            entity.HasOne(e => e.Plan)
                  .WithMany()
                  .HasForeignKey(e => e.PlanId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabIssuedQuestionEntity>(entity =>
        {
            entity.ToTable("vocab_issued_question", table =>
            {
                table.HasCheckConstraint("CK_vocab_issued_question_free_review", "plan_id IS NOT NULL OR kind=2");
                table.HasCheckConstraint("CK_vocab_issued_question_answer_shape", VocabularyLinkedReviewSchema.AnswerShape);
                table.HasCheckConstraint("CK_vocab_issued_question_family_hint", VocabularyLinkedReviewSchema.FamilyHint);
            });
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Kind).HasColumnType("smallint");
            entity.Property(e => e.Direction).HasColumnType("smallint");
            entity.HasIndex(e => new { e.StudentId, e.Kind, e.IssuedAt });
            entity.HasIndex(e => new { e.StudentId, e.WordKey, e.Kind });
            entity.HasOne(e => e.Student)
                  .WithMany()
                  .HasForeignKey(e => e.StudentId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Plan)
                  .WithMany()
                  .HasForeignKey(e => e.PlanId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabAttemptEntity>(entity =>
        {
            // 与 issued_question 一对一：主键即唯一约束，并发重复作答在此兜底。
            entity.HasKey(e => e.IssuedQuestionId);
            entity.Property(e => e.Result).HasColumnType("smallint");
            entity.Property(e => e.Rating).HasColumnType("smallint");
            entity.HasOne(e => e.Question)
                  .WithMany()
                  .HasForeignKey(e => e.IssuedQuestionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static bool TouchesMemoryCard(DbUpdateException error) =>
        error.Entries.Any(entry => entry.Metadata.ClrType == typeof(MemoryCardEntity));

    private static bool IsMemoryCardWriteConflict(DbUpdateException error) =>
        error is DbUpdateConcurrencyException ||
        error.InnerException is Npgsql.PostgresException { SqlState: "23505" };

    private static bool TouchesVocabPlan(DbUpdateException error) =>
        error.Entries.Any(entry => entry.Metadata.ClrType == typeof(VocabPlanEntity));

    private static bool IsVocabPlanWriteConflict(DbUpdateException error) =>
        error is DbUpdateConcurrencyException ||
        error.InnerException is Npgsql.PostgresException { SqlState: "23505" };

    private static bool TouchesVocabPlanDay(DbUpdateException error) =>
        error.Entries.Any(entry => entry.Metadata.ClrType == typeof(VocabPlanDayEntity));

    private static bool TouchesVocabAttempt(DbUpdateException error) =>
        error.Entries.Any(entry => entry.Metadata.ClrType == typeof(VocabAttemptEntity));

    private static bool IsWriteConflict(DbUpdateException error) =>
        error is DbUpdateConcurrencyException ||
        error.InnerException is Npgsql.PostgresException { SqlState: "23505" };
}
