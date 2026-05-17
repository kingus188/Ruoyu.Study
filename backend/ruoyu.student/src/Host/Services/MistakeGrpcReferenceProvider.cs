using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Student.Domain.Repositories;
using MistakeProto = Ruoyu.Study.Mistake.Contract.Protos;

namespace Ruoyu.Study.Student.Host.Services;

public class MistakeGrpcReferenceProvider : IMistakeReferenceProvider
{
    private readonly MistakeProto.MistakeGrpcService.MistakeGrpcServiceClient _mistakeClient;
    private readonly ILogger<MistakeGrpcReferenceProvider> _logger;

    public MistakeGrpcReferenceProvider(
        MistakeProto.MistakeGrpcService.MistakeGrpcServiceClient mistakeClient,
        ILogger<MistakeGrpcReferenceProvider> logger)
    {
        _mistakeClient = mistakeClient;
        _logger = logger;
    }

    public async Task<HashSet<string>> GetAllReferencedImagePathsAsync()
    {
        var response = await _mistakeClient.GetAllReferencedImagePathsAsync(
            new MistakeProto.Empty(),
            deadline: DateTime.UtcNow.AddSeconds(30));

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in response.ImagePaths)
        {
            if (!string.IsNullOrWhiteSpace(path))
                paths.Add(path);
        }

        return paths;
    }
}
