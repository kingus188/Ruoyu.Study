using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using Ruoyu.Study.Vocabulary.Infra.Database.Table;
using System;

namespace Ruoyu.Study.Vocabulary.Domain;

public static class VocabularyMeaningService
{
    public static Result<VocabularyMeaning> AddMeaning(string vocabularyId, VocabularyMeaning meaning)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var voc = VocabularyService.Get(vocabularyId, con);
            if (voc == null)
                return Result<VocabularyMeaning>.Fail("Word not found");

            // 1. 与主表同词性/释义冲突
            if (voc.PartOfSpeech == meaning.PartOfSpeech)
                return Result<VocabularyMeaning>.Fail("Duplicate meaning exists in main table");

            // 2. 副表同词性冲突
            if (db.Exist(VocabularyMeaningTable.TableName,
                    new WhereConditions()
                        .Add(VocabularyMeaningTable.VocabularyId, vocabularyId)
                        .Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech),
                    con))
                return Result<VocabularyMeaning>.Fail("Part of speech already exists");

            meaning.Id = Guid.NewGuid().ToString();
            meaning.VocabularyId = vocabularyId;
            meaning.CreatedAt = meaning.UpdatedAt = DateTime.UtcNow;

            if (db.Insert(meaning, con) != 1)
                return Result<VocabularyMeaning>.Fail("Insert meaning failed");

            db.Update(VocabularyTable.TableName,
                new InputValues().Add(VocabularyTable.MultiMeaning, true),
                new WhereConditions().Add(VocabularyTable.Id, vocabularyId), con);

            return Result<VocabularyMeaning>.Ok(meaning);
        });
    }

    public static Result<VocabularyMeaning> UpdateMeaning(VocabularyMeaning meaning)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con =>
        {
            var existing = db.SelectById<VocabularyMeaning>(meaning.Id, con);
            if (existing == null)
                return Result<VocabularyMeaning>.Fail("Meaning not found");

            var input = new InputValues();
            if (!string.IsNullOrWhiteSpace(meaning.PartOfSpeech) && meaning.PartOfSpeech != existing.PartOfSpeech)
                input.Add(VocabularyMeaningTable.PartOfSpeech, meaning.PartOfSpeech);
            if (!string.IsNullOrWhiteSpace(meaning.Meaning) && meaning.Meaning != existing.Meaning)
                input.Add(VocabularyMeaningTable.Meaning, meaning.Meaning);
            if (!string.IsNullOrWhiteSpace(meaning.Example) && meaning.Example != existing.Example)
                input.Add(VocabularyMeaningTable.Example, meaning.Example);

            if (input.Items.Count == 0)
                return Result<VocabularyMeaning>.Fail("No changes detected");

            input.Add(VocabularyMeaningTable.UpdatedAt, DateTime.UtcNow);
            var where = new WhereConditions().Add(VocabularyMeaningTable.Id, meaning.Id);

            return db.Update(VocabularyMeaningTable.TableName, input, where, con) == 1
                ? Result<VocabularyMeaning>.Ok(meaning)
                : Result<VocabularyMeaning>.Fail("Update failed");
        });
    }
}