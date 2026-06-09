using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ruoyu.Study.Mistake.Contract.Protos;

namespace Ruoyu.Study.Student.Host.Services.VlImageAnalysis;

public interface IMistakeSubmitter
{
    Task<SubmitMistakeUploadResponse> SubmitMistakeUploadAsync(
        string studentId,
        int subject,
        int grade,
        IReadOnlyList<string> imagePaths,
        string? comments,
        string sourceUploadId,
        CancellationToken cancellationToken);
}

public class GrpcMistakeSubmitter : IMistakeSubmitter
{
    private readonly MistakeGrpcService.MistakeGrpcServiceClient _client;

    public GrpcMistakeSubmitter(MistakeGrpcService.MistakeGrpcServiceClient client)
    {
        _client = client;
    }

    public async Task<SubmitMistakeUploadResponse> SubmitMistakeUploadAsync(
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

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        return await _client.SubmitMistakeUploadAsync(request, cancellationToken: cts.Token).ConfigureAwait(false);
    }
}
