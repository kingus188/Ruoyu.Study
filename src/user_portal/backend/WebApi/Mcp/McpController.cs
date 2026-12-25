using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;

namespace WebApi.Mcp;

[ApiController, Authorize, Route("api/mcp"), RequestSizeLimit(8192)]
public sealed class McpController(McpGrants grants, StudentAuthorizationService students,
    EmendaServiceOptions emenda, TimeProvider clock, IConfiguration config) : ControllerBase
{
    public sealed record Approval(string Code, string StudentId, string[] Tools);
    public sealed record Redemption(string Code, string Device);
    private bool Enabled => emenda.Enabled && emenda.CanUpload && !string.IsNullOrWhiteSpace(config["MistakeService:ApiKey"]);
    private string Owner => StudentAuthorizationService.GetAccountId(User)!;

    [AllowAnonymous, HttpPost("device")]
    public IResult Begin()
    {
        if (Request.Headers.ContainsKey("Origin")) return Results.StatusCode(403);
        return Enabled ? grants.Begin() : Results.StatusCode(503);
    }

    [AllowAnonymous, HttpPost("token")]
    public IResult Redeem(Redemption request) => Request.Headers.ContainsKey("Origin")
        ? Results.StatusCode(403) : grants.Redeem(request.Code, request.Device);

    [HttpGet("students")]
    public async Task<IActionResult> LinkedStudentsAsync([FromServices] IStudentInfoFetcher fetcher, CancellationToken ct)
    {
        try
        {
            var linked = await fetcher.FetchStrictAsync(Owner, ct);
            return Ok(linked.Select(student => new { student.Id, student.Name }));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or System.Text.Json.JsonException or OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPost("approve")]
    public async Task<IActionResult> ApproveAsync(Approval request, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(503);
        if (string.IsNullOrWhiteSpace(request.StudentId) || request.Code.Length != 12
            || request.Tools.Length == 0 || request.Tools.Any(tool => !EmendaTools.Names.Contains(tool))
            || request.Tools.Distinct().Count() != request.Tools.Length) return BadRequest();
        if (!long.TryParse(User.FindFirst("exp")?.Value, out var exp) || exp <= clock.GetUtcNow().ToUnixTimeSeconds())
            return Unauthorized();
        var student = await students.ValidateAsync(User, request.StudentId, ct);
        if (student == null) return Forbid();
        var phone = User.FindFirst("phone")?.Value ?? User.FindFirst("phone_number")?.Value;
        var grant = new McpGrants.Grant(Guid.NewGuid(), Owner, student, phone, request.Tools, request.Code[^4..]);
        return grants.Approve(request.Code, grant) ? Ok(new { grant.Id }) : Conflict();
    }

    [HttpGet("grants")]
    public IActionResult List() => Ok(new
    {
        enabled = Enabled,
        grants = grants.List(Owner).Select(g => new { g.Id, g.StudentId, g.Tools, g.DeviceSuffix })
    });

    [HttpDelete("grants/{id:guid}")]
    public IActionResult Revoke(Guid id) => grants.Revoke(Owner, id) ? NoContent() : NotFound();
}
