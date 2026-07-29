using AssistantWebApi.Controllers;
using AssistantWebApi.Database;
using AssistantWebApi.Database.Entity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AssistantWebApi.Tests;

public class AdminControllerPaginationTests
{
    [Fact]
    public void GetAssistants_NormalizesPaginationAndReturnsPageMetadata()
    {
        var serviceProvider = new Mock<IServiceProvider>();
        var databaseLogger = new Mock<ILogger<AssistantDbService>>();
        var database = new Mock<AssistantDbService>(serviceProvider.Object, databaseLogger.Object);
        var assistants = new List<AssistantAccount>
        {
            new()
            {
                Id = 1,
                UserId = "assistant-1",
                Phone = "13800138000",
                Username = "Assistant One",
                Subjects = [new() { Subject = 2 }],
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            }
        };
        database
            .Setup(s => s.GetAssistantsPage("assistant", 2, 1, 100))
            .Returns((assistants, 21));

        var controller = new AdminController(
            database.Object,
            Mock.Of<IHttpClientFactory>(),
            Mock.Of<IConfiguration>(),
            Mock.Of<ILogger<AdminController>>());

        var result = controller.GetAssistants("assistant", 2, 0, 500) as OkObjectResult;

        Assert.NotNull(result);
        dynamic response = result!.Value!;
        Assert.True((bool)response.GetType().GetProperty("success")!.GetValue(response)!);
        Assert.Equal(21, (int)response.GetType().GetProperty("total")!.GetValue(response)!);
        Assert.Equal(1, (int)response.GetType().GetProperty("page")!.GetValue(response)!);
        Assert.Equal(100, (int)response.GetType().GetProperty("pageSize")!.GetValue(response)!);
        database.Verify(s => s.GetAssistantsPage("assistant", 2, 1, 100), Times.Once);
    }
}
