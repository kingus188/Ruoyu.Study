using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class VocabularyScreeningBoundaryTests
{
    [Fact]
    public async Task ScreeningChecksStudentAndOnlyExposesPublicChoiceFields()
    {
        using var factory = new VocabularyFactory();
        var student = Guid.NewGuid();
        factory.AllowedStudents = [new StudentInfo { Id = student.ToString(), Name = "Fixture" }];
        using var client = factory.CreateClient();
        var path = $"/api/vocabulary/students/{student}/screening";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "fixture")])));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/vocabulary/students/{Guid.NewGuid()}/screening")).StatusCode);
        factory.Handler.Data = JsonNode.Parse("""{"question":{"position":1,"word":"word","correctOptionId":"private","options":[{"optionId":"one","text":"option","isCorrect":true}]}}""")!.AsObject();
        var task = Guid.NewGuid();
        var previousTaskId = Guid.NewGuid();
        (await client.PostAsJsonAsync(path, new { taskId = task, bookId = "next-book", previousTaskId })).EnsureSuccessStatusCode();
        Assert.Equal(previousTaskId.ToString(), factory.Handler.Requests.Last().Body!["previousTaskId"]!.ToString());
        var question = await client.PostAsJsonAsync($"{path}/{task}/next", new { });
        question.EnsureSuccessStatusCode();
        var review = await client.PostAsJsonAsync(path + "/reviews/next", new { });
        review.EnsureSuccessStatusCode();
        Assert.Equal(await question.Content.ReadAsStringAsync(), await review.Content.ReadAsStringAsync());
        var content = await question.Content.ReadAsStringAsync();
        Assert.Contains("optionId", content);
        Assert.DoesNotContain("correct", content, StringComparison.OrdinalIgnoreCase);
        factory.Handler.Data = JsonNode.Parse("""
            {"items":[
                {"outcome":"wrong","review":null,"meaningId":"m1","meaning":"hidden"},
                {"outcome":"unknown","review":null,"meaning":"shown immediately"},
                {"outcome":"wrong","review":"wrong","meaning":"shown after review"}
            ]}
            """)!.AsObject();
        var candidates = await client.GetFromJsonAsync<JsonObject>(path + "/candidates");
        var items = candidates!["data"]!["items"]!.AsArray();
        Assert.False(items[0]!.AsObject().ContainsKey("meaning"));
        Assert.Equal("m1", items[0]!["meaningId"]!.ToString());
        Assert.Equal("shown immediately", items[1]!["meaning"]!.ToString());
        Assert.Equal("shown after review", items[2]!["meaning"]!.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{path}/{task}/answers",
            new { questionId = Guid.NewGuid(), unknown = true, optionId = Guid.NewGuid() })).StatusCode);
    }
}
