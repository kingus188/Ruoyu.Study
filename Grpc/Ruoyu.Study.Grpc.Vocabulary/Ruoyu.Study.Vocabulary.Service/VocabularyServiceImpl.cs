using Grpc.Core;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyServiceImpl : VocabularyGrpcService.VocabularyGrpcServiceBase
{
    // 添加词汇
    public override async Task<AddResponse> Add(VocabularyDto request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Word))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Word is required"));

            return await Task.Run(() =>
            {
                var success = Domain.VocabularyService.Add(request.ToEntity(), out var isDuplicate);
                return new AddResponse
                {
                    Success = success,
                    ErrorMessage = isDuplicate ? "Vocabulary already exists" : success ? "" : "Failed to add vocabulary"
                };
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 删除词汇
    public override async Task<DeleteResponse> Delete(DeleteRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Id))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

            var success = await Task.Run(() => Domain.VocabularyService.Delete(request.Id));

            return new DeleteResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Vocabulary is referenced and cannot be deleted"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 更新词汇
    public override async Task<UpdateResponse> Update(VocabularyDto request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Id))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

            if (string.IsNullOrWhiteSpace(request.Word))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Word is required"));

            var success = await Task.Run(() => Domain.VocabularyService.Update(request.ToEntity()));

            return new UpdateResponse
            {
                Success = success,
                ErrorMessage = success ? "" : "Update failed (duplicate word or no changes)"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 获取单个词汇
    public override async Task<VocabularyDto> Get(GetRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Id))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

            var entity = await Task.Run(() => Domain.VocabularyService.Get(request.Id));

            if (entity == null)
                throw new RpcException(new Status(StatusCode.NotFound, $"Vocabulary ID {request.Id} not found"));

            return entity.ToDto();
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 搜索词汇
    public override async Task<VocabularyPageResult> Search(SearchRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Keyword))
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Keyword is required"));

            // 自动修正分页参数
            var page = request.Page > 0 ? request.Page : 1;
            var size = request.Size > 0 ? request.Size : 20;

            return await Task.Run(() =>
            {
                var entities = Domain.VocabularyService.Search(
                    request.Keyword,
                    out var totalPages,
                    out var totalCount,
                    page,
                    size
                );

                return new VocabularyPageResult
                {
                    Items = { entities.Select(e => e.ToDto())},
                    TotalPage = totalPages,
                    TotalCount = totalCount
                };
            });
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }
}