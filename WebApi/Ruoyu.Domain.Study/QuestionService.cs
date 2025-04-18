using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Question;
using System;

namespace Ruoyu.Domain.Study;

public static partial class QuestionService
{
    public delegate QuestionDbEngine QuestionDbHandler(int subject, int grade);

    public static QuestionEntity Add(QuestionDbEngine dbEngine, 
        byte[] image)
    {
        if (image == null || image.Length < 1)
        {
            throw new ArgumentNullException(nameof(image));
        }

        var entity = new QuestionEntity
        {
            Id = Guid.NewGuid().ToString(),
            Picture = image,
            CreatedAt = DateTime.UtcNow
        };

        return dbEngine.Insert(entity) == 1 ? entity : null;
    }
}