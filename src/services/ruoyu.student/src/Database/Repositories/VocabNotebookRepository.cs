using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Database.Repositories;

public sealed class VocabNotebookRepository : IVocabNotebookRepository
{
    private readonly StudentDbContext _dbContext;

    public VocabNotebookRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<VocabNotebookItemModel>> ListAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var entities = await _dbContext.VocabNotebookItems.AsNoTracking()
            .Where(item => item.StudentId == studentId)
            .OrderBy(item => item.AddedAt).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToList();
    }

    public async Task<VocabNotebookItemModel?> FindAsync(Guid studentId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VocabNotebookItems.AsNoTracking()
            .SingleOrDefaultAsync(item => item.StudentId == studentId && item.Id == itemId, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToModel(entity);
    }

    public async Task<VocabNotebookItemModel?> FindByKeyAsync(Guid studentId, CardKey key, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VocabNotebookItems.AsNoTracking()
            .SingleOrDefaultAsync(item => item.StudentId == studentId && item.WordKey == key.WordKey && item.MeaningKey == key.MeaningKey,
                cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToModel(entity);
    }

    public Task AddAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default) =>
        _dbContext.VocabNotebookItems.AddAsync(Apply(item, new VocabNotebookItemEntity()), cancellationToken).AsTask();

    public async Task UpdateAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VocabNotebookItems.FindAsync([item.Id], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Notebook item {item.Id} is not loaded and cannot be updated.");
        Apply(item, entity);
    }

    public async Task RemoveAsync(VocabNotebookItemModel item, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VocabNotebookItems.FindAsync([item.Id], cancellationToken).ConfigureAwait(false);
        if (entity is not null) _dbContext.VocabNotebookItems.Remove(entity);
    }

    public async Task<T> InRepeatableReadAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        // The in-memory provider used by the service tests has no transactions; PostgreSQL always opens one.
        await using var transaction = _dbContext.Database.IsRelational()
            ? await _dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false)
            : null;
        T result;
        try
        {
            result = await work().ConfigureAwait(false);
        }
        catch (Exception error) when (IsWriteConflict(error))
        {
            _dbContext.ChangeTracker.Clear();
            throw new VocabNotebookWriteConflictException();
        }

        if (transaction is not null) await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static bool IsWriteConflict(Exception error)
    {
        // Npgsql's execution strategy wraps a transient failure, such as a serialization failure, in InvalidOperationException.
        var update = error as DbUpdateException ?? (error as InvalidOperationException)?.InnerException as DbUpdateException;
        return update is DbUpdateConcurrencyException
            || update?.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.SerializationFailure };
    }

    private static VocabNotebookItemModel ToModel(VocabNotebookItemEntity entity) => new()
    {
        Id = entity.Id,
        StudentId = entity.StudentId,
        WordKey = entity.WordKey,
        MeaningKey = entity.MeaningKey,
        Word = entity.Word,
        PartOfSpeech = entity.PartOfSpeech,
        Meaning = entity.Meaning,
        Status = (VocabNotebookItemStatus)entity.Status,
        BookId = entity.BookId,
        WordId = entity.WordId,
        MeaningId = entity.MeaningId,
        SubmissionId = entity.SubmissionId,
        ReviewComment = entity.ReviewComment,
        Original = entity.OriginalWord is null || entity.OriginalMeaning is null
            ? null
            : new VocabNotebookOriginal(entity.OriginalWord, entity.OriginalPartOfSpeech, entity.OriginalMeaning),
        FamilySource = entity.FamilySourceWordKey is { } key && entity.FamilySourceWord is { } word
            && entity.FamilySourceWordId is { } wordId && entity.FamilyRelationType is { } relation && entity.FamilyDirection is { } direction
            ? new VocabNotebookFamilySource(key, word, wordId, relation, direction,
                entity.FamilyRelationId, entity.FamilySourceMeaningId, entity.FamilySourceBookId) : null,
        FamilyOnly = entity.FamilyOnly,
        AddedBy = (VocabNotebookActorType)entity.AddedBy,
        AddedByTeacherId = entity.AddedByTeacherId,
        AddedAt = entity.AddedAt,
        UpdatedAt = entity.UpdatedAt,
    };

    private static VocabNotebookItemEntity Apply(VocabNotebookItemModel item, VocabNotebookItemEntity entity)
    {
        entity.Id = item.Id;
        entity.StudentId = item.StudentId;
        entity.WordKey = item.WordKey;
        entity.MeaningKey = item.MeaningKey;
        entity.Word = item.Word;
        entity.PartOfSpeech = item.PartOfSpeech;
        entity.Meaning = item.Meaning;
        entity.Status = (short)item.Status;
        entity.BookId = item.BookId;
        entity.WordId = item.WordId;
        entity.MeaningId = item.MeaningId;
        entity.SubmissionId = item.SubmissionId;
        entity.ReviewComment = item.ReviewComment;
        entity.OriginalWord = item.Original?.Word;
        entity.OriginalPartOfSpeech = item.Original?.PartOfSpeech;
        entity.OriginalMeaning = item.Original?.Meaning;
        entity.FamilySourceWordKey = item.FamilySource?.WordKey;
        entity.FamilySourceWord = item.FamilySource?.Word;
        entity.FamilySourceWordId = item.FamilySource?.WordId;
        entity.FamilyRelationType = item.FamilySource?.RelationType;
        entity.FamilyDirection = item.FamilySource?.Direction;
        entity.FamilyRelationId = item.FamilySource?.RelationId;
        entity.FamilySourceMeaningId = item.FamilySource?.MeaningId;
        entity.FamilySourceBookId = item.FamilySource?.BookId;
        entity.FamilyOnly = item.FamilyOnly;
        entity.AddedBy = (short)item.AddedBy;
        entity.AddedByTeacherId = item.AddedByTeacherId;
        entity.AddedAt = item.AddedAt;
        entity.UpdatedAt = item.UpdatedAt;
        return entity;
    }
}
