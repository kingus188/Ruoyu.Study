using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IStudentVocabularyRepository
{
    Task AddRangeAsync(List<StudentVocabularyModel> models);
    Task<List<StudentVocabularyModel>> GetByStudentAndBookAsync(string studentId, string bookId);
    Task<StudentVocabularyModel?> GetByStudentBookWordAsync(string studentId, string bookId, string wordId);
    Task<List<StudentVocabularyModel>> GetReviewWordsAsync(string studentId, string bookId, DateTime now, int count);
    Task<bool> UpdateAsync(StudentVocabularyModel model);
    Task<List<string>> GetSelectedBookIdsAsync(string studentId);
}
