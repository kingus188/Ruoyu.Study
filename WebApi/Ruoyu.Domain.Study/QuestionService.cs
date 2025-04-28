using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using System;

namespace Ruoyu.Domain.Study;

public partial class QuestionService(int subject, int grade)
{
    public static event GetQuestionDbHandler GetQuestionDb;

    public int Subject { get; private init; } = subject;

    public int Grade { get; private init; } = grade;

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

    private QuestionDbEngine GetDbEngine()
    {
        if(Subject == 0 || Grade == 0)
        {
            throw new InvalidOperationException($"{nameof(Subject)} and {nameof(Grade)} not set");
        }
        var dbEngine = GetQuestionDb?.Invoke(Subject, Grade);
        if(dbEngine == null)
        {
            throw new Exception("Create question DB failed.");
        }
        return dbEngine;
    }
}

public delegate QuestionDbEngine GetQuestionDbHandler(int subject, int grade);