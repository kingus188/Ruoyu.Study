using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Library.Domain;

public class QuestionService
{
    public int Subject { get; }
    public int Grade { get; }

    public QuestionService(int subject, int grade)
    {
        Subject = subject;
        Grade = grade;
    }

    public Infra.Database.Entity.Question Add(string userId, Infra.Database.Entity.Question entity)
    {
        if (entity == null 
            || entity.Picture == null && string.IsNullOrEmpty(entity.Content))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UserId = userId;
        entity.Subject = Subject;
        entity.Grade = Grade;
        
        var db = GetDbEngine();
        return db.Insert(entity) == 1 ? entity : null;
    }

    /**********************************************************************/

    private QuestionDbEngine GetDbEngine()
    {
        if (Subject == 0 || Grade == 0)
            throw new InvalidOperationException($"{nameof(Subject)} and {nameof(Grade)} not set");

        var dbEngine = QuestionLibraryDb.GetQuestionDb(Subject, Grade);
        if (dbEngine == null)
            throw new Exception("Create question DB failed.");

        return dbEngine;
    }
}