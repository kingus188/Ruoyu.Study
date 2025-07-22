using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Convert;
using Qz.Infra.Database.Input;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Study.Vocabulary.Domain;

public static class VocabularyBookEntryService
{
    public static bool Add(string bookId, string wordId, int order = 0)
    {
        var dbEngine = DbContainer.Get();
        using var con = dbEngine.Executor.GetConnection();
        try
        {
            con.Open();

            if (Exists(bookId, wordId, con)) return false;

            var entry = new VocabularyBookEntry
            {
                BookId = bookId,
                WordId = wordId,
                SortOrder = order,
                AddedAt = DateTime.UtcNow
            };
            return dbEngine.Insert(entry, con) == 1;
        }
        finally
        {
            con.Close();
        }
    }

    public static bool Remove(string bookId, string wordId)
    {
        return DbContainer.Get().Executor.Execute(con =>
        {
            var where = new WhereConditions()
                .Add(VocabularyBookEntryTable.BookId, bookId)
                .Add(VocabularyBookEntryTable.WordId, wordId);

            return DbContainer.Get().Delete(VocabularyBookEntryTable.TableName, where, con) == 1;
        });
    }

    public static bool UpdateOrder(string bookId, string wordId, int newOrder)
    {
        return DbContainer.Get().Executor.Execute(con =>
        {
            var input = new InputValues()
                .Add(VocabularyBookEntryTable.SortOrder, newOrder);

            var where = new WhereConditions()
                .Add(VocabularyBookEntryTable.BookId, bookId)
                .Add(VocabularyBookEntryTable.WordId, wordId);

            return DbContainer.Get().Update(
                VocabularyBookEntryTable.TableName,
                input,
                where,
                con
            ) == 1;
        });
    }

    public static List<Infra.Database.Entity.Vocabulary> GetWords(string bookId)
    {
        var join = new JoinConditions(
            VocabularyBookEntryTable.TableName, VocabularyBookEntryTable.WordId,
            VocabularyTable.TableName, VocabularyTable.Id, JoinType.Left);
        var where = new WhereConditions()
            .Add(VocabularyBookEntryTable.BookId, bookId);
        var orderBy = new OrderByCondition(VocabularyBookEntryTable.SortOrder);

        return DbContainer.Get().Select(DbConverter.ToEntity<Infra.Database.Entity.Vocabulary>, join, where, orderBy);
    }

    public static List<VocabularyBook> GetBooks(string wordId)
    {
        var join = new JoinConditions(
            VocabularyBookEntryTable.TableName, VocabularyBookEntryTable.BookId,
            VocabularyBookTable.TableName, VocabularyBookTable.Id, JoinType.Left);
        var where = new WhereConditions()
            .Add(VocabularyBookEntryTable.WordId, wordId);

        return DbContainer.Get().Select(DbConverter.ToEntity<VocabularyBook>, join, where, null);
    }

    internal static bool HasEntries(string bookId, IDbConnection con)
    {
        var where = new WhereConditions()
            .Add(VocabularyBookEntryTable.BookId, bookId);

        return DbContainer.Get().Exist(VocabularyBookEntryTable.TableName, where, con);
    }

    internal static bool ExistsInAnyBook(string wordId, IDbConnection con)
    {
        var where = new WhereConditions()
            .Add(VocabularyBookEntryTable.WordId, wordId);

        return DbContainer.Get().Exist(VocabularyBookEntryTable.TableName, where, con);
    }

    private static bool Exists(string bookId, string wordId, IDbConnection con)
    {
        var where = new WhereConditions()
            .Add(VocabularyBookEntryTable.BookId, bookId)
            .Add(VocabularyBookEntryTable.WordId, wordId);

        return DbContainer.Get().Exist(VocabularyBookEntryTable.TableName, where, con);
    }
}