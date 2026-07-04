using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace AssistantWebApi.Tests;

public class EnumOptionsControllerTests : TestBase
{
    public EnumOptionsControllerTests(CustomWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task GetAll_AllowsAnonymousAccess()
    {
        var response = await Client.GetAsync("/api/enum-options");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_ReturnsFourArrays()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.TryGetProperty("uploadStatuses", out _));
        Assert.True(result.TryGetProperty("grades", out _));
        Assert.True(result.TryGetProperty("subjects", out _));
        Assert.True(result.TryGetProperty("reviewStatuses", out _));
    }

    [Fact]
    public async Task GetAll_UploadStatusesHasFiveItems()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var count = result.GetProperty("uploadStatuses").GetArrayLength();
        Assert.Equal(5, count);
    }

    [Fact]
    public async Task GetAll_GradesHasTwelveItems()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var count = result.GetProperty("grades").GetArrayLength();
        Assert.Equal(12, count);
    }

    [Fact]
    public async Task GetAll_SubjectsHasNineItems()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var count = result.GetProperty("subjects").GetArrayLength();
        Assert.Equal(9, count);
    }

    [Fact]
    public async Task GetAll_ReviewStatusesHasThreeItems()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var count = result.GetProperty("reviewStatuses").GetArrayLength();
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task GetAll_EachEnumItemHasThreeFields()
    {
        var response = await Client.GetAsync("/api/enum-options");

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();

        foreach (var item in result.GetProperty("subjects").EnumerateArray())
        {
            Assert.True(item.TryGetProperty("value", out var v) && v.GetInt32() > 0);
            Assert.True(item.TryGetProperty("name", out var n) && !string.IsNullOrEmpty(n.GetString()));
            Assert.True(item.TryGetProperty("displayName", out var d) && !string.IsNullOrEmpty(d.GetString()));
        }
    }
}
