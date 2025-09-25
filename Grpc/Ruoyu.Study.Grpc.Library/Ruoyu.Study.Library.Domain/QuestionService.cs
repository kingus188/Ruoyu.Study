using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Library.Infra.Database;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Study.Library.Domain;

public static class QuestionService
{
    public static Infra.Database.Entity.Question GetDetail(string questionId, int subject, int grade)
    {
        var db = GetQuestionDb(subject, grade);
        return db.Executor.Execute(con => GetDetail(db, con, questionId));
    }

    public static Infra.Database.Entity.Question GetDetail(QuestionDbEngine db, IDbConnection con, string questionId)
    {
        var question = db.SelectById<Infra.Database.Entity.Question>(questionId, con)
                        ?? throw new KeyNotFoundException("Question not found");
        return question;
    }

    public static List<Infra.Database.Entity.Question> Search(string keyword, int level, int type, int subject, int grade,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        var db = GetQuestionDb(subject, grade);
        return db.Executor.Execute(con => Search(db, con, keyword, level, type, out totalPages, out totalCount, page, size));
    }

    public static List<Infra.Database.Entity.Question> Search(QuestionDbEngine db, IDbConnection con, string keyword, int level, int type,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = new WhereConditions();
        
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where.Add(QuestionTable.Content, keyword, WhereOperator.Like);
        }
        
        if (level > 0)
        {
            where.Add(QuestionTable.Level, level);
        }
        
        if (type > 0)
        {
            where.Add(QuestionTable.Type, type);
        }

        var orderBy = new OrderByCondition(QuestionTable.CreatedAt, OrderDirection.Desc);

        return db.PageSelect<Infra.Database.Entity.Question>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount, con
        );
    }

    public static List<Infra.Database.Entity.Question> GetQuestions(int level, int type, int subject, int grade,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        var db = GetQuestionDb(subject, grade);
        return db.Executor.Execute(con => GetQuestions(db, con, level, type, out totalPages, out totalCount, page, size));
    }

    public static List<Infra.Database.Entity.Question> GetQuestions(QuestionDbEngine db, IDbConnection con, int level, int type,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = new WhereConditions();
        
        if (level > 0)
        {
            where.Add(QuestionTable.Level, level);
        }
        
        if (type > 0)
        {
            where.Add(QuestionTable.Type, type);
        }

        var orderBy = new OrderByCondition(QuestionTable.CreatedAt, OrderDirection.Desc);

        return db.PageSelect<Infra.Database.Entity.Question>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount, con
        );
    }

    public static Infra.Database.Entity.Question Add(string userId, Infra.Database.Entity.Question entity, int subject, int grade)
    {
        if (entity == null 
            || entity.Picture == null && string.IsNullOrEmpty(entity.Content))
        {
            throw new ArgumentNullException(nameof(entity));
        }

        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UserId = userId;
        entity.Subject = subject;
        entity.Grade = grade;
        
        var db = GetQuestionDb(subject, grade);
        return db.Insert(entity) == 1 ? entity : null;
    }

    /**********************************************************************/

    private static QuestionDbEngine GetQuestionDb(int subject, int grade)
    {
        return QuestionLibraryDb.GetQuestionDb(subject, grade);
    }
}
