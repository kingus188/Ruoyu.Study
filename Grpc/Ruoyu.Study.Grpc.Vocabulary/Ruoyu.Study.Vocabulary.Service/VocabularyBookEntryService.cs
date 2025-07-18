using Grpc.Core;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using Ruoyu.Study.Vocabulary.Domain;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyBookEntryGrpcServiceImpl : VocabularyBookEntryGrpcService.VocabularyBookEntryGrpcServiceBase
{
    // 向书籍添加单词
    public override async Task<BoolResponse> AddWord(BookEntryDto request, ServerCallContext context)
    {
        try
        {
            ValidateBookEntryRequest(request);

            var success = await Task.Run(() =>
                VocabularyBookEntryService.Add(request.BookId, request.WordId, request.Order));

            return new BoolResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Word already exists in this book"
            };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 从书籍删除单词
    public override async Task<BoolResponse> RemoveWord(BookEntryDto request, ServerCallContext context)
    {
        try
        {
            ValidateBookEntryRequest(request);

            var success = await Task.Run(() =>
                VocabularyBookEntryService.Remove(request.BookId, request.WordId));

            return new BoolResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Failed to remove word from book"
            };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 更新单词顺序
    public override async Task<BoolResponse> UpdateWordSort(BookEntryDto request, ServerCallContext context)
    {
        try
        {
            ValidateBookEntryRequest(request);

            if (request.Order < 0)
                throw new ArgumentException("Order value cannot be less than 0");

            var success = await Task.Run(() =>
                VocabularyBookEntryService.UpdateOrder(request.BookId, request.WordId, request.Order));

            return new BoolResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Failed to update word order"
            };
        }
        catch (RpcException)
        {
            throw;
        }
        catch (ArgumentException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 获取书籍的所有单词
    public override async Task<VocabularyDtoList> GetWords(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Book ID is required"));

        try
        {
            var words = await Task.Run(() => VocabularyBookEntryService.GetWords(request.Id));

            var response = new VocabularyDtoList();
            response.Words.AddRange(words.Select(p => p.ToDto()));

            return response;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 获取单词所属的所有书籍
    public override async Task<VocabularyBookDtoList> GetBooks(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Word ID is required"));

        try
        {
            var books = await Task.Run(() => VocabularyBookEntryService.GetBooks(request.Id));

            var response = new VocabularyBookDtoList();
            response.Books.AddRange(books.Select(p => p.ToDto()));

            return response;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    private static void ValidateBookEntryRequest(BookEntryDto request)
    {
        if (string.IsNullOrWhiteSpace(request.BookId))
            throw new ArgumentException("Book ID is required");

        if (string.IsNullOrWhiteSpace(request.WordId))
            throw new ArgumentException("Word ID is required");
    }
}