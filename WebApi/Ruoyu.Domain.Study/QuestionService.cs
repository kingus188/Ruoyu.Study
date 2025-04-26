using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using System;

namespace Ruoyu.Domain.Study;

public partial class QuestionService
{
    public static event GetQuestionDbHandler GetQuestionDb;

    public QuestionService(int subject, int grade)
    {
        Subject = subject;
        Grade = grade;
    }

    public int Subject { get; private set; }

    public int Grade { get; private set; }

    public QuestionEntity Add(byte[] image)
    {
        if (image == null || image.Length < 1)
        {
            throw new ArgumentNullException(nameof(image));
        }

        var entity = new QuestionEntity
        {
            Picture = image
        };
        return Add(entity);
    }

    public QuestionEntity Add(QuestionEntity entity)
    {
        if(entity == null 
            || entity.Picture == null && string.IsNullOrEmpty(entity.Content))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        return GetDbEngine().Insert(entity) == 1 ? entity : null;
    }

    private QuestionDbEngine GetDbEngine()
    {
        if(Subject == 0 || Grade == 0)
        {
            throw new InvalidOperationException($"{nameof(Subject)} and {nameof(Grade)} not set");
        }
        var dbEngine = GetQuestionDb.Invoke(Subject, Grade);
        if(dbEngine == null)
        {
            throw new Exception("Create question DB failed.");
        }
        return dbEngine;
    }
}

public delegate QuestionDbEngine GetQuestionDbHandler(int subject, int grade);