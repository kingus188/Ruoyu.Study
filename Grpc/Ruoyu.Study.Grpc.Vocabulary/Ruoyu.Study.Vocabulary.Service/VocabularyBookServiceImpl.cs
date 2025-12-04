using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Domain;
using Ruoyu.Study.Vocabulary.Infra.Database.Entity;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyBookServiceImpl : VocabularyBookGrpcService.VocabularyBookGrpcServiceBase
{
    #region 基础增改查

    public override async Task<BoolResponse> Add(VocabularyBookDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookName))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "BookName is required"));

        try
        {
            var entity = request.ToEntity();
            var result = await Task.Run(() => VocabularyBookService.Add(entity));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "Add failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> Update(VocabularyBookDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var entity = request.ToEntity();
            var result = await Task.Run(() => VocabularyBookService.Update(entity));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "Update failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookDto> Get(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var entity = await Task.Run(() => VocabularyBookService.Get(request.Id))
                          ?? throw new RpcException(new Status(StatusCode.NotFound, "Book not found"));
            return entity.ToDto();
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    #endregion

    #region 搜索与筛选

    public override async Task<VocabularyBookPageResult> Search(SearchBookRequest request, ServerCallContext context)
    {
        try
        {
            var (entities, totalPages, totalCount) = await Task.Run(() =>
            {
                var list = VocabularyBookService.Search(
                    keyword: request.Keyword ?? string.Empty,
                    page: request.Page > 0 ? request.Page : 1,
                    size: request.Size > 0 ? request.Size : 20,
                    totalPages: out var tp,
                    totalCount: out var tc);
                return (list, tp, tc);
            });

            var result = new VocabularyBookPageResult
            {
                TotalPage = totalPages,
                TotalCount = totalCount
            };
            result.Items.AddRange(entities.Select(e => e.ToDto()));
            return result;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookDtoList> GetByCategory(GetByCategoryRequest request, ServerCallContext context)
    {
        try
        {
            var entities = await Task.Run(() =>
                VocabularyBookService.GetByCategory(
                    category: request.Category,
                    grade: request.HasGrade ? request.Grade : null));

            var result = new VocabularyBookDtoList();
            result.Books.AddRange(entities.Select(e => e.ToDto()));
            return result;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookDtoList> GetAll(Empty request, ServerCallContext context)
    {
        try
        {
            var entities = await Task.Run(VocabularyBookService.GetAll);

            var result = new VocabularyBookDtoList();
            result.Books.AddRange(entities.Select(e => e.ToDto()));
            return result;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    #endregion

    #region 字典接口（无 out 参数，可直接 Task.Run）

    public override async Task<StringList> GetAllCategories(Empty _, ServerCallContext __)
    {
        var list = await Task.Run(VocabularyBookService.GetAllCategories);
        return new StringList { Items = { list } };
    }

    public override async Task<StringList> GetAllEducationLevels(Empty _, ServerCallContext __)
    {
        var list = await Task.Run(VocabularyBookService.GetAllEducationLevels);
        return new StringList { Items = { list } };
    }

    public override async Task<StringList> GetAllGrades(Empty _, ServerCallContext __)
    {
        var list = await Task.Run(VocabularyBookService.GetAllGrades);
        return new StringList { Items = { list } };
    }

    public override async Task<StringList> GetGradesByEducationLevel(StringRequest request, ServerCallContext __)
    {
        var list = await Task.Run(() =>
            VocabularyBookService.GetGradesByEducationLevel(request.Value));
        return new StringList { Items = { list } };
    }

    #endregion

    public override async Task<VocabularyDtoList> GetBookWords(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "BookId is required"));

        try
        {
            var words = await Task.Run(() => VocabularyBookService.GetWords(request.Id));
            return new VocabularyDtoList
            {
                Words = { words.Select(e => e.ToDto()) }
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> Delete(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Id is required"));

        try
        {
            var result = await Task.Run(() => VocabularyBookService.Delete(request.Id));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "Delete failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }
}

// ---------- 内部扩展方法 ----------
internal static class VocabularyBookExtensions
{
    public static VocabularyBook ToEntity(this VocabularyBookDto dto) => new()
    {
        Id = dto.Id,
        BookName = dto.BookName,
        Description = dto.Description,
        Publisher = dto.Publisher,
        EducationLevel = dto.EducationLevel,
        Grade = dto.Grade,
        Category = dto.Category,
        DisplayOrder = dto.DisplayOrder,
        Status = dto.Status,
        IconUrl = dto.IconUrl
    };

    public static VocabularyBookDto ToDto(this VocabularyBook entity) => new()
    {
        Id = entity.Id,
        BookName = entity.BookName,
        Description = entity.Description,
        Publisher = entity.Publisher,
        EducationLevel = entity.EducationLevel,
        Grade = entity.Grade,
        Category = entity.Category,
        DisplayOrder = entity.DisplayOrder,
        Status = entity.Status,
        IconUrl = entity.IconUrl
    };
}