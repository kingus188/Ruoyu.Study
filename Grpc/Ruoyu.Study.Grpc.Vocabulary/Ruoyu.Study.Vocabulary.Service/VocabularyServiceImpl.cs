using Grpc.Core;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Ruoyu.Study.Vocabulary.Service;

public class VocabularyServiceImpl : VocabularyGrpcService.VocabularyGrpcServiceBase
{
    // 添加词汇
    public override async Task<BoolResponse> Add(VocabularyDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Word))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Word is required"));

        try
        {
            var result = await Task.Run(() =>
            {
                var entity = request.ToEntity();
                return Domain.VocabularyService.Add(entity);
            });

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

    // 更新词汇
    public override async Task<BoolResponse> Update(VocabularyDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

        if (string.IsNullOrWhiteSpace(request.Word))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Word is required"));

        try
        {
            var result = await Task.Run(() =>
                Domain.VocabularyService.Update(request.ToEntity()));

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

    // 获取单个词汇
    public override async Task<VocabularyDto> Get(IdRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

        try
        {
            var (word, meanings) = await Task.Run(() => Domain.VocabularyService.GetDetail(request.Id));
            var dto = word.ToDto();
            dto.Meanings.AddRange(meanings.Select(m => m.ToDto()));
            return dto;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    // 搜索词汇
    public override async Task<VocabularyPageResult> Search(SearchRequest request, ServerCallContext context)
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

    public override async Task<BoolResponse> AddMeaning(VocabularyMeaningDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.VocabularyId)
            || string.IsNullOrWhiteSpace(request.PartOfSpeech) 
            || string.IsNullOrWhiteSpace(request.Meaning))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid request"));

        try
        {
            var result = await Task.Run(() =>
                Domain.VocabularyMeaningService.AddMeaning(request.VocabularyId, request.ToEntity()));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "AddMeaning failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }

    public override async Task<BoolResponse> UpdateMeaning(VocabularyMeaningDto request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "ID is required"));

        try
        {
            var result = await Task.Run(() =>
                Domain.VocabularyMeaningService.UpdateMeaning(request.ToEntity()));

            return new BoolResponse
            {
                Success = result.Success,
                ErrorMessage = result.Success ? "" : result.Error ?? "UpdateMeaning failed"
            };
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, ex.Message));
        }
    }
}