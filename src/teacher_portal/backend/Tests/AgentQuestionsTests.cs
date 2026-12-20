using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using TeacherWebApi.Controllers;
using Xunit;

namespace TeacherWebApi.Tests;

public sealed class AgentQuestionsTests : TestBase
{
    [Fact]
    public async Task DenyAbsentRoleSubjectAndUnlinkedStudentBeforeExchangeAsync()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IdentityService:Authority"] = "https://identity.example",
            ["IdentityService:AppId"] = "source", ["IdentityService:AppSecret"] = "synthetic",
            ["OpenAgent:Router"] = "https://router.example", ["OpenAgent:MeshClientCertificate"] = "true",
            ["OpenAgent:Enabled"] = "true", ["OpenAgent:ScopeSecret"] = new string('s', 32),
            ["OpenAgent:Audience"] = "resource", ["OpenAgent:Role"] = "staff",
            ["OpenAgent:Tenant"] = "tenant", ["OpenAgent:AgentId"] = "guide", ["OpenAgent:Accounts:0"] = "*"
        }).Build();
        using var gateway = new AgentGateway(config, _mockHttpClientFactory.Object);
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "staff")], "test")) };
        var controller = new AgentQuestionsController(gateway, _mockTeacherDbService.Object, _mockStudentInfoFetcher.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = context, ActionDescriptor = new()
                { AttributeRouteInfo = new() { Template = "api/agent-questions/conversations/{id}/stream" } } }
        };
        _mockTeacherDbService.Setup(t => t.IsTeacherByUserId("staff")).Returns(true);
        _mockTeacherDbService.Setup(t => t.GetSubjectsByUserId("staff")).Returns([2, 3]);
        _mockStudentInfoFetcher.Setup(f => f.FetchAsync("staff", It.IsAny<CancellationToken>())).ReturnsAsync([new() { Id = "alpha" }]);
        Assert.NotEqual(gateway.Select(new() { Id = "alpha" }, 2).ScopeId, gateway.Select(new() { Id = "alpha" }, 3).ScopeId);
        Assert.IsType<ForbidResult>(await controller.ForwardAsync("alpha", 1, "c", default));
        Assert.IsType<ForbidResult>(await controller.ForwardAsync("alpha", null, "c", default));
        Assert.IsType<ForbidResult>(await controller.ForwardAsync("other", 2, "c", default));
        _mockTeacherDbService.Setup(t => t.IsTeacherByUserId("staff")).Returns(false);
        Assert.IsType<ForbidResult>(await controller.ForwardAsync("alpha", 2, "c", default));
        _mockHttpClientFactory.Verify(x => x.CreateClient("AgentToken"), Times.Never);
    }
}
