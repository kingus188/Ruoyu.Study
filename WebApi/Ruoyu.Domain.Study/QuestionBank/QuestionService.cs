using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using System;

namespace Ruoyu.Domain.Study.QuestionBank;

public class QuestionService(int subject, int grade) : QuestionServiceBase(subject, grade)
{
    public QuestionEntity Add(string userId, string studentId, MistakeProcessLogEntity processLog)
    {
        var entity = new QuestionEntity
        {
            Picture = processLog.Image,
            MistakeId = processLog.MistakeId,
            StudentId = studentId
        };
        return Add(userId, entity);
    }

    public QuestionEntity Add(string userId, QuestionEntity entity)
    {
        if(entity == null 
            || entity.Picture == null && string.IsNullOrEmpty(entity.Content))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UserId = userId;
        return GetDbEngine().Insert(entity) == 1 ? entity : null;
    }
}