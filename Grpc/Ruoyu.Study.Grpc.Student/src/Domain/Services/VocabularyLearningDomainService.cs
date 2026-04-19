using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Domain.Services;

public class VocabularyLearningDomainService
{
    private readonly IStudentVocabularyRepository _vocabularyRepository;
    private readonly IVocabularyDailyStatRepository _dailyStatRepository;
    private readonly IUnitOfWork _unitOfWork;

    public VocabularyLearningDomainService(
        IStudentVocabularyRepository vocabularyRepository,
        IVocabularyDailyStatRepository dailyStatRepository,
        IUnitOfWork unitOfWork)
    {
        _vocabularyRepository = vocabularyRepository;
        _dailyStatRepository = dailyStatRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<(int imported, int skipped)> ImportVocabularyAsync(string studentId, string bookId, List<string> wordIds)
    {
        if (string.IsNullOrEmpty(bookId) || wordIds == null || !wordIds.Any())
            return (0, 0);

        var existing = await _vocabularyRepository.GetByStudentAndBookAsync(studentId, bookId);
        var existingWordIds = existing.Select(e => e.WordId).ToHashSet();

        var newWords = wordIds
            .Where(id => !string.IsNullOrEmpty(id) && !existingWordIds.Contains(id))
            .Distinct()
            .ToList();

        if (!newWords.Any())
            return (0, wordIds.Count);

        var now = DateTime.UtcNow;
        var models = newWords.Select(wordId => new StudentVocabularyModel
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            BookId = bookId,
            WordId = wordId,
            AddedAt = now,
            NextReview = now,
            ReviewCount = 0,
            CorrectCount = 0,
            MasteryLevel = (int)MasteryLevel.NotMastered
        }).ToList();

        await _vocabularyRepository.AddRangeAsync(models);
        await _unitOfWork.SaveChangesAsync();

        return (models.Count, wordIds.Count - models.Count);
    }

    public async Task<List<StudentVocabularyModel>> GetReviewWordsAsync(string studentId, string bookId, int count)
    {
        var now = DateTime.UtcNow;
        return await _vocabularyRepository.GetReviewWordsAsync(studentId, bookId, now, count);
    }

    public async Task<bool> RecordReviewAsync(string studentId, string bookId, string wordId, bool isCorrect)
    {
        var model = await _vocabularyRepository.GetByStudentBookWordAsync(studentId, bookId, wordId);
        if (model == null) return false;

        model.ReviewCount++;
        if (isCorrect) model.CorrectCount++;
        model.LastReview = DateTime.UtcNow;
        model.NextReview = CalculateNextReview(model.ReviewCount, model.CorrectCount, model.LastReview.Value);
        model.MasteryLevel = (int)CalculateMasteryLevel(model.ReviewCount, model.CorrectCount);

        await RecordDailyStatAsync(studentId, bookId, isCorrect);

        await _vocabularyRepository.UpdateAsync(model);
        await _unitOfWork.SaveChangesAsync();

        return true;
    }

    public async Task<LearningProgress> GetLearningProgressAsync(string studentId, string bookId)
    {
        var allRecords = await _vocabularyRepository.GetByStudentAndBookAsync(studentId, bookId);
        var now = DateTime.UtcNow;

        return new LearningProgress
        {
            BookId = bookId,
            Imported = allRecords.Count,
            Learned = allRecords.Count(e => e.LastReview.HasValue),
            Due = allRecords.Count(e => e.NextReview <= now),
            Mastered = allRecords.Count(e => e.MasteryLevel == (int)MasteryLevel.Mastered),
            CompletionRate = allRecords.Any() ?
                (double)allRecords.Count(e => e.MasteryLevel == (int)MasteryLevel.Mastered) / allRecords.Count : 0
        };
    }

    public async Task<bool> UpdateMasteryLevelAsync(string studentId, string bookId, string wordId, MasteryLevel level)
    {
        var model = await _vocabularyRepository.GetByStudentBookWordAsync(studentId, bookId, wordId);
        if (model == null) return false;

        model.MasteryLevel = (int)level;
        await _vocabularyRepository.UpdateAsync(model);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<List<string>> GetSelectedBookIdsAsync(string studentId)
    {
        return await _vocabularyRepository.GetSelectedBookIdsAsync(studentId);
    }

    private async Task RecordDailyStatAsync(string studentId, string bookId, bool isCorrect)
    {
        var statDate = DateTime.UtcNow.Date.ToString("yyyy-MM-dd");
        var stat = await _dailyStatRepository.GetByStudentBookDateAsync(studentId, bookId, statDate);

        if (stat == null)
        {
            stat = new VocabularyDailyStatModel
            {
                Id = Guid.NewGuid(),
                StudentId = studentId,
                BookId = bookId,
                Date = statDate,
                ReviewCount = 1,
                CorrectCount = isCorrect ? 1 : 0
            };
            await _dailyStatRepository.AddAsync(stat);
        }
        else
        {
            stat.ReviewCount++;
            if (isCorrect) stat.CorrectCount++;
            await _dailyStatRepository.UpdateAsync(stat);
        }
        await _unitOfWork.SaveChangesAsync();
    }

    private static DateTime CalculateNextReview(int reviewCount, int correctCount, DateTime lastReview)
    {
        double intervalDays = reviewCount switch
        {
            1 => 1,
            2 => 3,
            3 => 7,
            4 => 14,
            5 => 30,
            _ => 60
        };

        double accuracy = reviewCount > 0 ? (double)correctCount / reviewCount : 0;
        if (accuracy > 0.8)
            intervalDays *= 1.5;
        else if (accuracy < 0.5)
            intervalDays *= 0.5;

        return lastReview.AddDays(Math.Max(intervalDays, 0.04));
    }

    private static MasteryLevel CalculateMasteryLevel(int reviewCount, int correctCount)
    {
        if (reviewCount >= 5 && correctCount > 0)
        {
            var accuracy = (double)correctCount / reviewCount;
            if (accuracy >= 0.8)
                return MasteryLevel.Mastered;
        }

        if (reviewCount >= 2)
            return MasteryLevel.InReview;

        return MasteryLevel.NotMastered;
    }
}

public class LearningProgress
{
    public string BookId { get; set; } = string.Empty;
    public int Imported { get; set; }
    public int Learned { get; set; }
    public int Due { get; set; }
    public int Mastered { get; set; }
    public double CompletionRate { get; set; }
}
