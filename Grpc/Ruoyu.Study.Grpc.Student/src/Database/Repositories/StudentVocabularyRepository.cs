using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class StudentVocabularyRepository : IStudentVocabularyRepository
{
    private readonly StudentDbContext _dbContext;

    public StudentVocabularyRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddRangeAsync(List<StudentVocabularyModel> models)
    {
        var entities = models.Select(m => new StudentVocabularyEntity
        {
            Id = m.Id,
            StudentId = m.StudentId,
            BookId = m.BookId,
            WordId = m.WordId,
            AddedAt = m.AddedAt,
            NextReview = m.NextReview,
            ReviewCount = m.ReviewCount,
            CorrectCount = m.CorrectCount,
            LastReview = m.LastReview,
            MasteryLevel = m.MasteryLevel
        }).ToList();
        await _dbContext.StudentVocabularies.AddRangeAsync(entities);
    }

    public async Task<List<StudentVocabularyModel>> GetByStudentAndBookAsync(string studentId, string bookId)
    {
        var entities = await _dbContext.StudentVocabularies
            .Where(v => v.StudentId == studentId && v.BookId == bookId)
            .ToListAsync();

        return entities.Select(e => new StudentVocabularyModel
        {
            Id = e.Id,
            StudentId = e.StudentId,
            BookId = e.BookId,
            WordId = e.WordId,
            AddedAt = e.AddedAt,
            NextReview = e.NextReview,
            ReviewCount = e.ReviewCount,
            CorrectCount = e.CorrectCount,
            LastReview = e.LastReview,
            MasteryLevel = e.MasteryLevel
        }).ToList();
    }

    public async Task<StudentVocabularyModel?> GetByStudentBookWordAsync(string studentId, string bookId, string wordId)
    {
        var entity = await _dbContext.StudentVocabularies
            .FirstOrDefaultAsync(v => v.StudentId == studentId && v.BookId == bookId && v.WordId == wordId);

        if (entity == null) return null;

        return new StudentVocabularyModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            BookId = entity.BookId,
            WordId = entity.WordId,
            AddedAt = entity.AddedAt,
            NextReview = entity.NextReview,
            ReviewCount = entity.ReviewCount,
            CorrectCount = entity.CorrectCount,
            LastReview = entity.LastReview,
            MasteryLevel = entity.MasteryLevel
        };
    }

    public async Task<List<StudentVocabularyModel>> GetReviewWordsAsync(string studentId, string bookId, DateTime now, int count)
    {
        var entities = await _dbContext.StudentVocabularies
            .Where(v => v.StudentId == studentId && v.BookId == bookId && v.NextReview <= now)
            .OrderBy(v => v.NextReview)
            .Take(count)
            .ToListAsync();

        return entities.Select(e => new StudentVocabularyModel
        {
            Id = e.Id,
            StudentId = e.StudentId,
            BookId = e.BookId,
            WordId = e.WordId,
            AddedAt = e.AddedAt,
            NextReview = e.NextReview,
            ReviewCount = e.ReviewCount,
            CorrectCount = e.CorrectCount,
            LastReview = e.LastReview,
            MasteryLevel = e.MasteryLevel
        }).ToList();
    }

    public async Task<bool> UpdateAsync(StudentVocabularyModel model)
    {
        var entity = await _dbContext.StudentVocabularies.FindAsync(model.Id);
        if (entity == null) return false;

        entity.ReviewCount = model.ReviewCount;
        entity.CorrectCount = model.CorrectCount;
        entity.LastReview = model.LastReview;
        entity.NextReview = model.NextReview;
        entity.MasteryLevel = model.MasteryLevel;
        return true;
    }

    public async Task<List<string>> GetSelectedBookIdsAsync(string studentId)
    {
        return await _dbContext.StudentVocabularies
            .Where(v => v.StudentId == studentId)
            .Select(v => v.BookId)
            .Distinct()
            .ToListAsync();
    }
}
