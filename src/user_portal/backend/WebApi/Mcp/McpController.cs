using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using WebApi.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions;

namespace WebApi.Mcp;

[ApiController, Authorize, Route("api/mcp"), RequestSizeLimit(8192)]
public sealed class McpController(McpGrants grants, StudentAuthorizationService students,
    EmendaServiceOptions emenda, TimeProvider clock) : ControllerBase
{
    public sealed record Approval(string Code, string StudentId, string[] Tools);
    public sealed record Redemption(string Code, string Device);
    private string Owner => StudentAuthorizationService.GetAccountId(User)!;

    [AllowAnonymous, HttpPost("device")]
    public IResult Begin()
    {
        if (Request.Headers.ContainsKey("Origin")) return Results.StatusCode(403);
        return emenda.Enabled && emenda.CanUpload ? grants.Begin() : Results.StatusCode(503);
    }

    [AllowAnonymous, HttpPost("token")]
    public IResult Redeem(Redemption request) => Request.Headers.ContainsKey("Origin")
        ? Results.StatusCode(403) : grants.Redeem(request.Code, request.Device);

    [HttpPost("approve")]
    public async Task<IActionResult> ApproveAsync(Approval request, CancellationToken ct)
    {
        if (!emenda.Enabled || !emenda.CanUpload) return StatusCode(503);
        if (string.IsNullOrWhiteSpace(request.StudentId) || request.Code.Length != 12
            || request.Tools.Length == 0 || request.Tools.Any(tool => !EmendaTools.Names.Contains(tool))
            || request.Tools.Distinct().Count() != request.Tools.Length) return BadRequest();
        if (!long.TryParse(User.FindFirst("exp")?.Value, out var exp) || exp <= clock.GetUtcNow().ToUnixTimeSeconds())
            return Unauthorized();
        var student = await students.ValidateAsync(User, request.StudentId, ct);
        if (student == null) return Forbid();
        var expires = DateTimeOffset.FromUnixTimeSeconds(Math.Min(exp, clock.GetUtcNow().AddHours(2).ToUnixTimeSeconds()));
        var phone = User.FindFirst("phone")?.Value ?? User.FindFirst("phone_number")?.Value;
        var grant = new McpGrants.Grant(Guid.NewGuid(), Owner, student, Request.Headers.Authorization.ToString(),
            phone, request.Tools, expires, request.Code[^4..], HttpContext.Items[typeof(PortalSessionManager)] as Guid?);
        return grants.Approve(request.Code, grant) ? Ok(new { grant.Id, grant.Expires }) : Conflict();
    }

    [HttpGet("grants")]
    public IActionResult List() => Ok(new
    {
        enabled = emenda.Enabled && emenda.CanUpload,
        grants = grants.List(Owner).Select(g => new { g.Id, g.StudentId, g.Tools, g.Expires, g.DeviceSuffix })
    });

    [HttpDelete("grants/{id:guid}")]
    public IActionResult Revoke(Guid id) => grants.Revoke(Owner, id) ? NoContent() : NotFound();
}
