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

        if (!VocabularyBookCategories.IsValidCategory(request.Category))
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

        if (!VocabularyBookCategories.IsValidCategory(request.Category))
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

    public override async Task<BookCategories> GetCategories(Empty request, ServerCallContext context)
    {
        try
        {
            return await Task.Run(() =>
            {
                var categories = new BookCategories();

                // 使用常量类中的分类
                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.PrimarySchool,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.PrimarySchool)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.JuniorHigh,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.JuniorHigh)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.SeniorHigh,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.SeniorHigh)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.CET4,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.CET4)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.CET6,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.CET6)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.Professional,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.Professional)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.Postgraduate,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.Postgraduate)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.BusinessEnglish,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.BusinessEnglish)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.DailyConversation,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.DailyConversation)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.TravelEnglish,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.TravelEnglish)
                });

                categories.Categories.Add(new BookCategories.Types.CategoryItem
                {
                    Id = VocabularyBookCategories.KidsEnglish,
                    Name = VocabularyBookCategories.GetName(VocabularyBookCategories.KidsEnglish)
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
        if (!VocabularyBookCategories.IsValidCategory(request.Category))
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