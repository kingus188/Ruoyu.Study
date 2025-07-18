using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Domain;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyBookServiceImpl : VocabularyBookGrpcService.VocabularyBookGrpcServiceBase
{
    public override async Task<BoolResponse> Add(VocabularyBookDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.BookName))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book name is required"));

        if (!BookCategories.IsValidCategory(request.Category))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid category value"));

        try
        {
            return await Task.Run(() =>
            {
                var success = VocabularyBookService.Add(request.ToEntity(), out var isDuplicate);
                return new BoolResponse
                {
                    Success = !isDuplicate && success,
                    ErrorMessage = isDuplicate ? "Book name already exists" : success ? "" : "Failed to add book"
                };
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> Delete(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book ID is required"));

        try
        {
            var success = await Task.Run(() => VocabularyBookService.Delete(request.Id));
            return new BoolResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Book contains entries and cannot be deleted"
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
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book ID is required"));

        if (string.IsNullOrWhiteSpace(request.BookName))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book name is required"));

        if (!BookCategories.IsValidCategory(request.Category))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid category value"));

        try
        {
            var success = await Task.Run(() => VocabularyBookService.Update(request.ToEntity()));
            return new BoolResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Update failed (duplicate name or no changes)"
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
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book ID is required"));

        try
        {
            var entity = await Task.Run(() => VocabularyBookService.Get(request.Id));
            if (entity == null)
                throw new RpcException(new Status(StatusCode.NotFound, $"Book ID {request.Id} not found"));

            return entity.ToDto();
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookPageResult> Search(SearchBookRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Keyword))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Keyword is required"));

        try
        {
            // 自动修正分页参数
            var page = request.Page > 0 ? request.Page : 1;
            var size = request.Size > 0 ? request.Size : 20;

            return await Task.Run(() =>
            {
                var entities = VocabularyBookService.Search(
                    request.Keyword,
                    out var totalPages,
                    out var totalCount,
                    page,
                    size
                );

                var result = new VocabularyBookPageResult
                {
                    TotalPage = totalPages,
                    TotalCount = totalCount
                };

                result.Items.AddRange(entities.Select(e => e.ToDto()));
                return result;
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookCategories> GetCategories(Empty request, ServerCallContext context)
    {
        try
        {
            return await Task.Run(() =>
            {
                var categories = new VocabularyBookCategories();

                // 使用常量类中的分类
                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.PrimarySchool,
                    Name = BookCategories.GetName(BookCategories.PrimarySchool)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.JuniorHigh,
                    Name = BookCategories.GetName(BookCategories.JuniorHigh)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.SeniorHigh,
                    Name = BookCategories.GetName(BookCategories.SeniorHigh)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.CET4,
                    Name = BookCategories.GetName(BookCategories.CET4)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.CET6,
                    Name = BookCategories.GetName(BookCategories.CET6)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.Professional,
                    Name = BookCategories.GetName(BookCategories.Professional)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.Postgraduate,
                    Name = BookCategories.GetName(BookCategories.Postgraduate)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.BusinessEnglish,
                    Name = BookCategories.GetName(BookCategories.BusinessEnglish)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.DailyConversation,
                    Name = BookCategories.GetName(BookCategories.DailyConversation)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.TravelEnglish,
                    Name = BookCategories.GetName(BookCategories.TravelEnglish)
                });

                categories.Categories.Add(new VocabularyBookCategories.Types.CategoryItem
                {
                    Id = BookCategories.KidsEnglish,
                    Name = BookCategories.GetName(BookCategories.KidsEnglish)
                });

                return categories;
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<VocabularyBookDtoList> GetByCategory(GetByCategoryRequest request, ServerCallContext context)
    {
        if (!BookCategories.IsValidCategory(request.Category))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid category value"));

        try
        {
            return await Task.Run(() =>
            {
                var entities = VocabularyBookService.GetByCategory(
                    request.Category,
                    request.Grade
                );

                var result = new VocabularyBookDtoList();
                result.Books.AddRange(entities.Select(e => e.ToDto()));

                return result;
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }
}