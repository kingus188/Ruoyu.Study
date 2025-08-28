using Ruoyu.Infrastructure.Study.Database;
using System;

namespace Ruoyu.Domain.Study.QuestionBank;

public abstract class QuestionServiceBase(int subject, int grade)
{
    public static event GetQuestionDbHandler GetQuestionDb;

    public int Subject { get; private init; } = subject;
    public int Grade { get; private init; } = grade;

    protected QuestionDbEngine GetDbEngine()
    {
        if (Subject == 0 || Grade == 0)
            throw new InvalidOperationException($"{nameof(Subject)} and {nameof(Grade)} not set");

        var dbEngine = GetQuestionDb?.Invoke(Subject, Grade);
        if (dbEngine == null)
            throw new Exception("Create question DB failed.");

        return dbEngine;
    }
}

public delegate QuestionDbEngine GetQuestionDbHandler(int subject, int grade);