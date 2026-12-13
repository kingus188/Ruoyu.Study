using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using TeacherWebApi.Services;
using Xunit;

namespace TeacherWebApi.Tests;

public sealed class HomeworkAssignmentAttachmentTests
{
    [Fact]
    public async Task Build_PromotesManyImages_AndPreservesExistingImagesAndLinks()
    {
        var student = Guid.NewGuid().ToString();
        var homework = Guid.NewGuid();
        var oldPath = $"uploads/homework_assignments/{homework:D}/{student}/{Guid.NewGuid():N}.jpg";
        var parts = new List<string> { Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N") };
        var paths = parts.Select(part => $"uploads/homework_assignments/{homework:D}/{student}/{part}.jpg").ToList();
        var client = new Mock<IStudentHttpClient>();
        client.Setup(c => c.PromoteHomeworkAssignmentImagesAsync(student, homework.ToString(), It.Is<List<string>>(p => p.SequenceEqual(parts)), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeworkImagesResult { Success = true, ImagePaths = paths });
        var existing = new JsonObject { ["attachments"] = new JsonArray(
            new JsonObject { ["kind"] = "image", ["imagePath"] = oldPath },
            new JsonObject { ["kind"] = "link", ["url"] = "https://example.org/old" }) };
        var input = new JsonObject { ["assignmentImagePartIds"] = new JsonArray(parts.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray()) };
        List<string>? registered = null;
        var result = await HomeworkAssignmentAttachments.BuildAsync(input, existing, homework, student, client.Object, default,
            values => { registered = values; return Task.CompletedTask; });
        registered.Should().Equal(paths);
        result.Should().HaveCount(4);
        result![0]!["imagePath"]!.GetValue<string>().Should().Be(oldPath);
        result[1]!["imagePath"]!.GetValue<string>().Should().Be(paths[0]);
        result[2]!["imagePath"]!.GetValue<string>().Should().Be(paths[1]);
        result[3]!["url"]!.GetValue<string>().Should().Be("https://example.org/old");
    }

    [Theory]
    [InlineData("{\"assignmentLinks\":[\"javascript:alert(1)\"]}", "HOMEWORK_INVALID_LINK")]
    [InlineData("{\"assignmentLinks\":[\"https://user:secret@example.org\"]}", "HOMEWORK_INVALID_LINK")]
    [InlineData("{\"assignmentImagePaths\":[\"uploads/homework/another-student.jpg\"]}", "HOMEWORK_INVALID_IMAGE_PATH")]
    [InlineData("{\"assignmentImagePartIds\":[\"../other\"]}", "HOMEWORK_INVALID_IMAGE_PATH")]
    public async Task Build_RejectsUnsafeInputsBeforePromotion(string json, string code)
    {
        var client = new Mock<IStudentHttpClient>(MockBehavior.Strict);
        var action = () => HomeworkAssignmentAttachments.BuildAsync(JsonNode.Parse(json)!.AsObject(), null,
            Guid.NewGuid(), Guid.NewGuid().ToString(), client.Object, default);
        await action.Should().ThrowAsync<ArgumentException>().WithMessage(code);
        client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Build_OmittedFieldsPreserveOldAttachments_ExplicitEmptyClearsThem()
    {
        var existing = JsonNode.Parse("{\"attachments\":[{\"kind\":\"link\",\"url\":\"https://example.org\"}]}")!.AsObject();
        (await HomeworkAssignmentAttachments.BuildAsync(new(), existing, Guid.NewGuid(), "old-student-id", null, default)).Should().BeNull();
        var input = JsonNode.Parse("{\"assignmentImagePaths\":[],\"assignmentLinks\":[]}")!.AsObject();
        (await HomeworkAssignmentAttachments.BuildAsync(input, existing, Guid.NewGuid(), "old-student-id", null, default)).Should().BeEmpty();
    }

    [Fact]
    public async Task ExerciseLinksAreFixedOnEditAndCannotBeAddedAsOrdinaryUrls()
    {
        var student = Guid.NewGuid().ToString();
        var url = $"https://portal.test/api/students/{student}/analysis-reports/{Guid.NewGuid()}/revisions/1/files/{Guid.NewGuid()}?subject=3&exercise=1";
        var item = new JsonObject { ["kind"] = "link", ["url"] = url, ["displayName"] = "English.pdf" };
        var existing = new JsonObject { ["attachments"] = new JsonArray(item) };
        var input = new JsonObject { ["assignmentLinks"] = new JsonArray() };
        var result = await HomeworkAssignmentAttachments.BuildAsync(input, existing, Guid.NewGuid(), student, null, default);
        Assert.True(JsonNode.DeepEquals(item, Assert.Single(result!)));
        input["assignmentLinks"] = new JsonArray(url);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            HomeworkAssignmentAttachments.BuildAsync(input, null, Guid.NewGuid(), student, null, default));
    }

    [Fact]
    public async Task RegistrationFailure_PreventsImagePromotion()
    {
        var client = new Mock<IStudentHttpClient>(MockBehavior.Strict);
        var input = new JsonObject { ["assignmentImagePartIds"] = new JsonArray(Guid.NewGuid().ToString("N")) };
        var action = () => HomeworkAssignmentAttachments.BuildAsync(input, null, Guid.NewGuid(), Guid.NewGuid().ToString(),
            client.Object, default, _ => throw new HttpRequestException("Homework unavailable"));
        await action.Should().ThrowAsync<HttpRequestException>();
        client.VerifyNoOtherCalls();
    }
}
