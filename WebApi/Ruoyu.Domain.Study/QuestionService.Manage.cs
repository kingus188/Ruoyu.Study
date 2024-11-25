using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using System;

namespace Ruoyu.Domain.Study;

partial class QuestionService
{
    public static QuestionEntity Add(QuestionDbEngine dbEngine, byte[] picture)
    {
        if(picture == null || picture .Length < 1)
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
}