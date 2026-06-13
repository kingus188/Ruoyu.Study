using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Homework.Contract.Protos;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class GrpcUploadDispatcher : IUploadDispatcher
{
    private readonly HomeworkGrpcService.HomeworkGrpcServiceClient _homeworkClient;
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly HttpClient _httpClient;
    private readonly ILogger<GrpcUploadDispatcher> _logger;
    private readonly string _homeworkHttpAddress;
    private readonly string _mistakeHttpAddress;

    public GrpcUploadDispatcher(
        HomeworkGrpcService.HomeworkGrpcServiceClient homeworkClient,
        MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        HttpClient httpClient,
        ILogger<GrpcUploadDispatcher> logger,
        string homeworkHttpAddress,
        string mistakeHttpAddress)
    {
        _homeworkClient = homeworkClient;
        _mistakeClient = mistakeClient;
        _httpClient = httpClient;
        _logger = logger;
        _homeworkHttpAddress = homeworkHttpAddress;
        _mistakeHttpAddress = mistakeHttpAddress;
    }

    public async Task<bool> IsHomeworkServiceAvailableAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var response = await _httpClient.GetAsync(_homeworkHttpAddress, cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Homework service health check failed: {Message}", ex.Message);
            return false;
        }
    }

    public async Task<bool> IsMistakeServiceAvailableAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var response = await _httpClient.GetAsync(_mistakeHttpAddress, cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Mistake service health check failed: {Message}", ex.Message);
            return false;
        }
    }

    public async Task<bool> DispatchToHomeworkAsync(
        string studentId, int subject, int grade, List<string> imagePaths, string? comments)
    {
        try
        {
            var request = new CreateHomeworkRequest
            {
                StudentId = studentId,
                Subject = subject,
                Grade = grade,
                Comments = comments ?? string.Empty
            };
            request.ImagePaths.AddRange(imagePaths);

            var response = await _homeworkClient.CreateHomeworkAsync(request);

            if (response.Success)
            {
                _logger.LogInformation(
                    "Dispatched upload record to homework service: HomeworkId={HomeworkId}",
                    response.HomeworkId);
                return true;
            }

            _logger.LogWarning(
                "Failed to dispatch upload record to homework service: {ErrorMessage}",
                response.ErrorMessage);
            return false;
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex,
                "gRPC error dispatching upload record to homework service: {StatusCode} - {Detail}",
                ex.StatusCode, ex.Status.Detail);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error dispatching upload record to homework service");
            return false;
        }
    }

    public async Task<bool> DispatchToMistakeAsync(
        string studentId, int subject, int grade, List<string> imagePaths, string? comments, string sourceUploadId)
    {
        try
        {
            var request = new SubmitMistakeUploadRequest
            {
                StudentId = studentId,
                Subject = subject,
                Grade = grade,
                Comments = comments ?? string.Empty,
                SourceUploadId = sourceUploadId
            };
            request.ImagePaths.AddRange(imagePaths);

            var response = await _mistakeClient.SubmitMistakeUploadAsync(request);

            if (response.Success)
            {
                _logger.LogInformation(
                    "Dispatched upload record to mistake service: {ItemCount} items created",
                    response.CreatedItemIds.Count);
                return true;
            }

            _logger.LogWarning(
                "Failed to dispatch upload record to mistake service: {ErrorMessage}",
                response.ErrorMessage);
            return false;
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex,
                "gRPC error dispatching upload record to mistake service: {StatusCode} - {Detail}",
                ex.StatusCode, ex.Status.Detail);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error dispatching upload record to mistake service");
            return false;
        }
    }

    public async Task<MistakeSubmitResult> SubmitMistakeUploadAsync(
        string studentId,
        int subject,
        int grade,
        IReadOnlyList<string> imagePaths,
        string? comments,
        string sourceUploadId,
        CancellationToken cancellationToken)
    {
        var request = new SubmitMistakeUploadRequest
        {
            StudentId = studentId,
            Subject = subject,
            Grade = grade,
            Comments = comments ?? string.Empty,
            SourceUploadId = sourceUploadId
        };
        request.ImagePaths.AddRange(imagePaths);
        var response = await _mistakeClient.SubmitMistakeUploadAsync(request, cancellationToken: cancellationToken);
        return new MistakeSubmitResult
        {
            Success = response.Success,
            ErrorMessage = response.ErrorMessage,
            CreatedItemIds = response.CreatedItemIds.ToList()
        };
    }
}
