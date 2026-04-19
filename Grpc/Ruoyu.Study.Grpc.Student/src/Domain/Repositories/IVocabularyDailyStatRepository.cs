using System;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IVocabularyDailyStatRepository
{
    Task AddAsync(VocabularyDailyStatModel model);
    Task<VocabularyDailyStatModel?> GetByStudentBookDateAsync(string studentId, string bookId, string date);
    Task<bool> UpdateAsync(VocabularyDailyStatModel model);
}
