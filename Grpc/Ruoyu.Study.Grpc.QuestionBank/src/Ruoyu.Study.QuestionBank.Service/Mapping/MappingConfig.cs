using System;
using Google.Protobuf;
using Mapster;
using Ruoyu.Study.QuestionBank.Contract.Protos;
using Ruoyu.Study.QuestionBank.Database.Entity;

namespace Ruoyu.Study.QuestionBank.Service.Mapping;

public static class MappingConfig
{
    public static void RegisterMappings()
    {
        // Question 映射
        TypeAdapterConfig<Question, QuestionDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.CreatedAt, src => src.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.UpdatedAt, src => src.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.PicturePaths, src => src.PicturePathList)
            .Map(dest => dest.Content, src => src.Content ?? "")
            .Map(dest => dest.UserId, src => src.UserId ?? "")
            .Map(dest => dest.StudentId, src => src.StudentId ?? "")
            .Map(dest => dest.MistakeId, src => src.MistakeId ?? "");

        TypeAdapterConfig<QuestionDto, Question>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.PicturePaths, src => System.Text.Json.JsonSerializer.Serialize(src.PicturePaths))
            .Map(dest => dest.Content, src => src.Content)
            .Map(dest => dest.UserId, src => src.UserId)
            .Map(dest => dest.StudentId, src => src.StudentId)
            .Map(dest => dest.MistakeId, src => string.IsNullOrEmpty(src.MistakeId) ? null : src.MistakeId)
            .Ignore(dest => dest.CreatedAt)
            .Ignore(dest => dest.UpdatedAt)
            .Ignore(dest => dest.QuestionKnowledges);

        // Knowledge 映射
        TypeAdapterConfig<Knowledge, KnowledgeDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.ParentId, src => src.ParentId ?? "")
            .Map(dest => dest.Name, src => src.Name)
            .Map(dest => dest.Description, src => src.Description ?? "")
            .Map(dest => dest.CreatedBy, src => src.CreatedBy ?? "")
            .Map(dest => dest.CreatedAt, src => src.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.IsReferenced, src => src.IsReferenced)
            .Map(dest => dest.Subject, src => src.Subject ?? 0)
            .Map(dest => dest.Grade, src => src.Grade ?? 0)
            .Map(dest => dest.UpdatedBy, src => src.UpdatedBy ?? "")
            .Map(dest => dest.UpdatedAt, src => MapNullableDateTime(src.UpdatedAt));

        TypeAdapterConfig<KnowledgeDto, Knowledge>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.ParentId, src => MapEmptyString(src.ParentId))
            .Map(dest => dest.Name, src => src.Name)
            .Map(dest => dest.Description, src => src.Description)
            .Map(dest => dest.IsReferenced, src => src.IsReferenced)
            .Map(dest => dest.Subject, src => MapZeroToNull(src.Subject))
            .Map(dest => dest.Grade, src => MapZeroToNull(src.Grade))
            .Map(dest => dest.UpdatedBy, src => MapEmptyString(src.UpdatedBy))
            .Ignore(nameof(KnowledgeDto.CreatedBy))
            .Ignore(nameof(KnowledgeDto.CreatedAt))
            .Ignore(nameof(Knowledge.Children))
            .Ignore(nameof(Knowledge.QuestionKnowledges));

        // Mistake 映射
        TypeAdapterConfig<Mistake, MistakeDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.StudentId, src => src.StudentId)
            .Map(dest => dest.Subject, src => src.Subject)
            .Map(dest => dest.Grade, src => src.Grade)
            .Map(dest => dest.Date, src => src.Date.ToString("yyyy-MM-dd HH:mm:ss"))
            .Map(dest => dest.ThumbPaths, src => src.ThumbPathList)
            .Map(dest => dest.ImagePaths, src => src.ImagePathList)
            .Map(dest => dest.Content, src => src.Content ?? "")
            .Map(dest => dest.CorrectAnswer, src => src.CorrectAnswer ?? "")
            .Map(dest => dest.StudentAnswer, src => src.StudentAnswer ?? "")
            .Map(dest => dest.Type, src => (MistakeType)src.Type)
            .Map(dest => dest.LibraryId, src => src.LibraryId ?? "")
            .Map(dest => dest.Comments, src => src.Comments ?? "")
            .Map(dest => dest.IsArchived, src => src.IsArchived);

        TypeAdapterConfig<MistakeDto, Mistake>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.StudentId, src => src.StudentId)
            .Map(dest => dest.Subject, src => src.Subject)
            .Map(dest => dest.Grade, src => src.Grade)
            .Map(dest => dest.Content, src => src.Content)
            .Map(dest => dest.CorrectAnswer, src => src.CorrectAnswer)
            .Map(dest => dest.StudentAnswer, src => src.StudentAnswer)
            .Map(dest => dest.Type, src => (int)src.Type)
            .Map(dest => dest.LibraryId, src => string.IsNullOrEmpty(src.LibraryId) ? null : src.LibraryId)
            .Map(dest => dest.Comments, src => src.Comments)
            .Map(dest => dest.IsArchived, src => src.IsArchived)
            .Ignore(dest => dest.CreatedAt)
            .Ignore(dest => dest.UpdatedAt)
            .Ignore(dest => dest.Date);

        // QuestionKnowledge 映射
        TypeAdapterConfig<QuestionKnowledge, QuestionKnowledgeDto>.NewConfig()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.QuestionId, src => src.QuestionId)
            .Map(dest => dest.KnowledgeId, src => src.KnowledgeId)
            .Map(dest => dest.Weight, src => src.Weight);
    }

    private static string MapNullableDateTime(DateTime? dateTime)
    {
        return dateTime.HasValue ? dateTime.Value.ToString("yyyy-MM-dd HH:mm:ss") : "";
    }

    private static string? MapEmptyString(string value)
    {
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static int? MapZeroToNull(int value)
    {
        return value == 0 ? null : value;
    }
}
