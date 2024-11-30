using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Ruoyu.Domain.Study;

public static partial class QuestionService
{
    public static QuestionEntity Add(QuestionDbEngine dbEngine, 
        byte[] picture)
    {
        if (picture == null || picture.Length < 1)
        {
            throw new ArgumentNullException(nameof(picture));
        }
        var entity = new QuestionEntity
        {
            Id = Guid.NewGuid().ToString(),
            Picture = picture,
            CreatedAt = DateTime.UtcNow
        };

        dbEngine.Insert(entity);
        return entity;
    }

    public static List<byte[]> GetPictures(QuestionDbEngine dbEngine, 
        List<TaskEntity> tasks)
    {
        // TODO : performance
        var result = new List<byte[]>();
        dbEngine.Executor.Execute(con =>
        {
            foreach (var task in tasks)
            {
                var question = dbEngine.Select<QuestionEntity>(task.LibraryId, con).FirstOrDefault();
                if(question != null)
                {
                    result.Add(question.Picture);
                }
            }
        });

        return result;
    }
}