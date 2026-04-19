using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class VocabularyDailyStatRepository : IVocabularyDailyStatRepository
{
    private readonly StudentDbContext _dbContext;

    public VocabularyDailyStatRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(VocabularyDailyStatModel model)
    {
        var entity = new VocabularyDailyStatEntity
        {
            Id = model.Id,
            StudentId = model.StudentId,
            BookId = model.BookId,
            Date = model.Date,
            ReviewCount = model.ReviewCount,
            CorrectCount = model.CorrectCount
        };
        await _dbContext.VocabularyDailyStats.AddAsync(entity);
    }

    public async Task<VocabularyDailyStatModel?> GetByStudentBookDateAsync(string studentId, string bookId, string date)
    {
        var entity = await _dbContext.VocabularyDailyStats
            .FirstOrDefaultAsync(v => v.StudentId == studentId && v.BookId == bookId && v.Date == date);

        if (entity == null) return null;

        return new VocabularyDailyStatModel
        {
            Id = entity.Id,
            StudentId = entity.StudentId,
            BookId = entity.BookId,
            Date = entity.Date,
            ReviewCount = entity.ReviewCount,
            CorrectCount = entity.CorrectCount
        };
    }

    public async Task<bool> UpdateAsync(VocabularyDailyStatModel model)
    {
        var entity = await _dbContext.VocabularyDailyStats.FindAsync(model.Id);
        if (entity == null) return false;

        entity.ReviewCount = model.ReviewCount;
        entity.CorrectCount = model.CorrectCount;
        return true;
    }
}
