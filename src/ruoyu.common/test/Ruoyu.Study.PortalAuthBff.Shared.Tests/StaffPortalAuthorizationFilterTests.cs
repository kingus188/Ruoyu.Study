using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Authorization;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

/// <summary>
/// Unit tests for <see cref="StaffPortalAuthorizationFilter"/> (IKMFVO): staff portals require a
/// verified staff member, from the portal's own role store, for every non-anonymous action of the
/// guarded shared assemblies. Real-host coverage lives in the Teacher and Assistant Portal tests.
/// </summary>
public class StaffPortalAuthorizationFilterTests
{
    private static readonly Assembly GuardedAssembly = typeof(GuardedTestController).Assembly;

    private readonly Mock<IRoleStore> _roleStore = new(MockBehavior.Strict);
    private readonly CapturingLogger _logger = new();

    [Fact]
    public async Task VerifiedStaff_PassesAndUsesNameIdentifier()
    {
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("staff-1", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var context = CreateContext(User(nameIdentifier: "staff-1", sub: "other"));

        await CreateFilter().OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
        _roleStore.Verify(s => s.IsRoleByUserIdAsync("staff-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VerifiedStaff_FallsBackToSubClaim()
    {
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("staff-2", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var context = CreateContext(User(nameIdentifier: null, sub: "staff-2"));

        await CreateFilter().OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
    }

    [Theory]
    [InlineData("student")]
    [InlineData("teacher")]
    [InlineData("assistant")]
    public async Task AccountNotInRoleStore_IsForbiddenWhateverTheRoleClaim(string roleClaim)
    {
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("account-1", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var context = CreateContext(User(nameIdentifier: "account-1", sub: "account-1", role: roleClaim));

        await CreateFilter().OnAuthorizationAsync(context);

        AssertError(context.Result, StatusCodes.Status403Forbidden, "STAFF_FORBIDDEN", "当前账号不具备该门户的教职权限");
    }

    [Fact]
    public async Task MissingAccountId_IsForbiddenWithoutRoleStoreCall()
    {
        var context = CreateContext(User(nameIdentifier: null, sub: null, role: "teacher"));

        await CreateFilter().OnAuthorizationAsync(context);

        AssertError(context.Result, StatusCodes.Status403Forbidden, "STAFF_FORBIDDEN", "当前账号不具备该门户的教职权限");
        _roleStore.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RoleStoreFailure_Returns503AndLogsOnlyTheExceptionType()
    {
        const string secret = "connection-string-password-canary";
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("staff-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException(secret));
        var context = CreateContext(User(nameIdentifier: "staff-1", sub: "staff-1"));

        await CreateFilter().OnAuthorizationAsync(context);

        AssertError(context.Result, StatusCodes.Status503ServiceUnavailable, "STAFF_CHECK_UNAVAILABLE", "权限校验暂不可用，请稍后重试");
        _logger.Messages.Should().ContainSingle().Which.Should().Contain(nameof(InvalidOperationException));
        _logger.Messages.Should().NotContain(m => m.Contains(secret));
        _logger.Exceptions.Should().BeEmpty();
    }

    [Fact]
    public async Task NonCallerCancellationFromRoleStore_IsTreatedAsUnavailable()
    {
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("staff-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("timeout"));
        var context = CreateContext(User(nameIdentifier: "staff-1", sub: "staff-1"));

        await CreateFilter().OnAuthorizationAsync(context);

        AssertError(context.Result, StatusCodes.Status503ServiceUnavailable, "STAFF_CHECK_UNAVAILABLE", "权限校验暂不可用，请稍后重试");
    }

    [Fact]
    public async Task CallerCancellationDuringRoleCheck_Propagates()
    {
        using var caller = new CancellationTokenSource();
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("staff-1", It.IsAny<CancellationToken>()))
            .Returns<string, CancellationToken>(async (_, ct) =>
            {
                caller.Cancel();
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                return true;
            });
        var context = CreateContext(User(nameIdentifier: "staff-1", sub: "staff-1"), caller.Token);

        await FluentActions.Awaiting(() => CreateFilter().OnAuthorizationAsync(context))
            .Should().ThrowAsync<OperationCanceledException>();
        context.Result.Should().BeNull();
    }

    [Fact]
    public async Task AlreadyCanceledRequest_PropagatesBeforeRoleStoreCall()
    {
        var context = CreateContext(User(nameIdentifier: "staff-1", sub: "staff-1"), new CancellationToken(true));

        await FluentActions.Awaiting(() => CreateFilter().OnAuthorizationAsync(context))
            .Should().ThrowAsync<OperationCanceledException>();
        _roleStore.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ControllerOutsideGuardedAssemblies_IsNotChecked()
    {
        var context = CreateContext(User(nameIdentifier: null, sub: null), controller: typeof(EnumOptionsController));

        await CreateFilter().OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
        _roleStore.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AllowAnonymousAction_IsNotChecked()
    {
        var context = CreateContext(User(nameIdentifier: null, sub: null), allowAnonymous: true);

        await CreateFilter().OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
        _roleStore.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NonControllerAction_IsNotChecked()
    {
        var actionContext = new ActionContext(
            new DefaultHttpContext { User = User(nameIdentifier: null, sub: null) },
            new RouteData(),
            new ActionDescriptor());
        var context = new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());

        await CreateFilter().OnAuthorizationAsync(context);

        context.Result.Should().BeNull();
        _roleStore.VerifyNoOtherCalls();
    }

    [Fact]
    public void Factory_RequiresAtLeastOneAssembly()
    {
        FluentActions.Invoking(() => new StaffPortalAuthorizationFilterFactory(Array.Empty<Assembly>()))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task Factory_CreatesAFilterFromTheRequestServicesPerRequest()
    {
        _roleStore.Setup(s => s.IsRoleByUserIdAsync("account-1", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(_roleStore.Object)
            .BuildServiceProvider();
        var factory = new StaffPortalAuthorizationFilterFactory(new[] { GuardedAssembly });

        factory.IsReusable.Should().BeFalse();
        var filter = factory.CreateInstance(services).Should().BeOfType<StaffPortalAuthorizationFilter>().Subject;
        var context = CreateContext(User(nameIdentifier: "account-1", sub: "account-1"));
        await filter.OnAuthorizationAsync(context);

        AssertError(context.Result, StatusCodes.Status403Forbidden, "STAFF_FORBIDDEN", "当前账号不具备该门户的教职权限");
    }

    [Fact]
    public void MvcOptionsExtension_AddsTheFilterFactory()
    {
        var options = new MvcOptions();

        options.AddStaffPortalAuthorization(GuardedAssembly);

        options.Filters.Should().ContainSingle().Which.Should().BeOfType<StaffPortalAuthorizationFilterFactory>();
    }

    private StaffPortalAuthorizationFilter CreateFilter()
        => new(new HashSet<Assembly> { GuardedAssembly }, _roleStore.Object, _logger);

    private static AuthorizationFilterContext CreateContext(
        ClaimsPrincipal user,
        CancellationToken requestAborted = default,
        Type? controller = null,
        bool allowAnonymous = false)
    {
        var controllerType = controller ?? typeof(GuardedTestController);
        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = controllerType.GetTypeInfo(),
            MethodInfo = typeof(GuardedTestController).GetMethod(nameof(GuardedTestController.Act))!,
            EndpointMetadata = allowAnonymous ? new List<object> { new AllowAnonymousAttribute() } : new List<object>(),
        };
        var httpContext = new DefaultHttpContext { User = user, RequestAborted = requestAborted };
        return new AuthorizationFilterContext(
            new ActionContext(httpContext, new RouteData(), descriptor),
            new List<IFilterMetadata>());
    }

    private static ClaimsPrincipal User(string? nameIdentifier, string? sub, string? role = null)
    {
        var claims = new List<Claim>();
        if (nameIdentifier != null) claims.Add(new Claim(ClaimTypes.NameIdentifier, nameIdentifier));
        if (sub != null) claims.Add(new Claim("sub", sub));
        if (role != null) claims.Add(new Claim("role", role));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static void AssertError(IActionResult? result, int status, string errorCode, string message)
    {
        var objectResult = result.Should().BeOfType<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(status);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(objectResult.Value));
        json.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
        json.RootElement.GetProperty("errorCode").GetString().Should().Be(errorCode);
        json.RootElement.GetProperty("message").GetString().Should().Be(message);
    }

    // Not discovered as an endpoint by the test host; only its type and assembly are used.
    [NonController]
    public sealed class GuardedTestController : ControllerBase
    {
        public IActionResult Act() => Ok();
    }

    private sealed class CapturingLogger : ILogger<StaffPortalAuthorizationFilter>
    {
        public List<string> Messages { get; } = new();
        public List<Exception> Exceptions { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (exception != null) Exceptions.Add(exception);
        }
    }
}
