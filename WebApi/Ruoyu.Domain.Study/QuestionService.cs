using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using System;
using System.Collections.Generic;

namespace Ruoyu.Domain.Study;

public static partial class QuestionService
{
    public static QuestionEntity Add(QuestionDbEngine dbEngine, byte[] picture)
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

    public static List<string> GetPicBase64(QuestionDbEngine dbEngine, 
        List<string> libIds)
    {
        return new List<string>();
    }
}