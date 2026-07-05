using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;

/// <summary>
/// Concrete test subclass of <see cref="PortalSsoControllerBase"/> exposing the
/// SSO/Callback/CheckRole endpoints under <c>api/auth/*</c> routes for testing.
/// Provides fixed values for the four abstract properties:
/// <c>Role="testrole"</c>, <c>LocalStoragePrefix="test"</c>,
/// <c>DefaultOrigin="http://localhost:5000"</c>, <c>RoleFieldName="isTestRole"</c>.
/// </summary>
[Route("api/auth")]
[ApiController]
public class TestPortalSsoController : PortalSsoControllerBase
{
    public TestPortalSsoController(
        IIdentityTokenExchange tokenExchange,
        IRoleStore roleStore,
        ILogger<TestPortalSsoController> logger)
        : base(tokenExchange, roleStore, logger)
    {
    }

    protected override string Role => "testrole";
    protected override string LocalStoragePrefix => "test";
    protected override string DefaultOrigin => "http://localhost:5000";
    protected override string RoleFieldName => "isTestRole";

    /// <summary>
    /// Test endpoint that delegates to <see cref="PortalSsoControllerBase.CheckRoleCore"/>
    /// so the shared base's <c>ValidateAdminRequest</c> + role-store logic can be tested.
    /// </summary>
    [HttpGet("check-test")]
    public Task<IActionResult> CheckTest() => CheckRoleCore();
}
