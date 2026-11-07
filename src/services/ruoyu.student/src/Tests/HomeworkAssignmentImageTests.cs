using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Service;
using Ruoyu.Study.Student.Service.Dtos;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class HomeworkAssignmentImageTests
{
    private readonly Guid _homework = Guid.NewGuid(), _student = Guid.NewGuid();
    private readonly Mock<IOssService> _storage = new();
    private string PathFor(Guid part) => $"uploads/homework_assignments/{_homework:D}/{_student:D}/{part:N}.jpg";
    private static async Task<IResult> Invoke(string method, params object[] args) =>
        await (Task<IResult>)typeof(OssHttpEndpoints).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args)!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_CleansAllImagesAndThumbnails_ReportsStorageFailures(bool fail)
    {
        var paths = new List<string> { PathFor(Guid.NewGuid()), PathFor(Guid.NewGuid()) };
        _storage.Setup(s => s.DeleteAsync(It.IsAny<string>())).ReturnsAsync(true);
        if (fail) _storage.Setup(s => s.DeleteAsync(paths[1])).ReturnsAsync(false);
        var result = await Invoke("DeleteAssignmentImages", new HomeworkImagesRequest
            { HomeworkId = _homework.ToString(), StudentId = _student.ToString(), ImagePaths = paths }, _storage.Object);
        Assert.Equal(fail ? 500 : 200, ((IStatusCodeHttpResult)result).StatusCode);
        foreach (var path in paths)
        {
            _storage.Verify(s => s.DeleteAsync(path), Times.Once);
            foreach (var thumbnail in ThumbnailHelper.GetAllThumbnailPaths(path))
                _storage.Verify(s => s.DeleteAsync(thumbnail), Times.Once);
        }
        if (!fail) foreach (var path in paths)
            _storage.Verify(s => s.DeleteAsync($"uploads/staging/{System.IO.Path.GetFileNameWithoutExtension(path)}/upload.jpg"), Times.Once);
    }

    [Theory]
    [InlineData("submission")]
    [InlineData("another-homework")]
    [InlineData("traversal")]
    public async Task Delete_RejectsPathsOutsideAssignmentScopeBeforeTouchingStorage(string kind)
    {
        var path = PathFor(Guid.NewGuid());
        path = kind switch { "submission" => path.Replace("homework_assignments", "homework"),
            "another-homework" => path.Replace(_homework.ToString(), Guid.NewGuid().ToString()), _ => path + "/../other.jpg" };
        var result = await Invoke("DeleteAssignmentImages", new HomeworkImagesRequest
            { HomeworkId = _homework.ToString(), StudentId = _student.ToString(), ImagePaths = new() { path } }, _storage.Object);
        Assert.Equal(400, ((IStatusCodeHttpResult)result).StatusCode);
        _storage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Promotion_UsesSeparatePrefix_AndRetainsStagingForSaveRetries()
    {
        var parts = new List<string> { Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N") };
        _storage.Setup(s => s.ObjectExistsAsync(It.IsAny<string>())).ReturnsAsync((string path) => path.StartsWith("uploads/staging/"));
        var result = await Invoke("PromoteAssignmentImages", new PromoteHomeworkImagesRequest
            { HomeworkId = _homework.ToString(), StudentId = _student.ToString(), PartIds = parts }, _storage.Object, NullLoggerFactory.Instance);
        Assert.Equal(200, ((IStatusCodeHttpResult)result).StatusCode);
        foreach (var part in parts)
            _storage.Verify(s => s.CopyObjectAsync($"uploads/staging/{part}/upload.jpg", PathFor(Guid.ParseExact(part, "N"))), Times.Once);
        _storage.Verify(s => s.DeleteAsync(It.IsAny<string>()), Times.Never);
    }
}
