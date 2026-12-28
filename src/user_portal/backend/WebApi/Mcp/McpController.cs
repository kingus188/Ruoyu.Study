using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;

namespace WebApi.Mcp;

[ApiController, Authorize, Route("api/mcp"), RequestSizeLimit(8192)]
public sealed class McpController(McpGrants grants, IStudentInfoFetcher students,
    EmendaServiceOptions emenda, McpToolCatalog catalog, TimeProvider clock, IConfiguration config, IHttpClientFactory clients) : ControllerBase
{
    public sealed record Approval(string Code, string? StudentId, string[] Tools, Guid? ReplaceGrantId = null, bool AllStudents = false);
    public sealed record Redemption(string Code, string Device);
    private bool Enabled => catalog.Enabled;
    private string Owner => StudentAuthorizationService.GetAccountId(User)!;
    private string? Phone => User.FindFirst("phone")?.Value ?? User.FindFirst("phone_number")?.Value;
    private Task<TeacherMembership?> ExamStaffAsync(CancellationToken ct) =>
        Enabled && emenda.Enabled && emenda.CanUpload && ExamOperations.Enabled(config) ?
            TeacherMembership.ReadMcpAsync(clients, Owner, Phone, config["MistakeService:ApiKey"], ct) :
            Task.FromResult<TeacherMembership?>(null);

    [AllowAnonymous, HttpPost("device")]
    public async Task<IResult> BeginAsync(CancellationToken ct)
    {
        if (Request.Headers.ContainsKey("Origin")) return Results.StatusCode(403);
        return Enabled ? await grants.BeginAsync(ct) : Results.StatusCode(503);
    }

    [AllowAnonymous, HttpPost("token")]
    public async Task<IResult> RedeemAsync(Redemption request, CancellationToken ct) => Request.Headers.ContainsKey("Origin")
        ? Results.StatusCode(403) : await grants.RedeemAsync(request.Code, request.Device, ct);

    [HttpGet("students")]
    public async Task<IActionResult> LinkedStudentsAsync(CancellationToken ct)
    {
        try
        {
            var linked = await students.FetchStrictAsync(Owner, ct);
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
        if ((request.AllStudents ? request.StudentId != null : string.IsNullOrWhiteSpace(request.StudentId))
            || request.Code.Length != 12
            || request.Tools.Length == 0 || request.Tools.Any(tool =>
                !catalog.Available(tool) && ExamOperations.Find(tool) == null)
            || request.Tools.Distinct().Count() != request.Tools.Length) return BadRequest();
        if (!long.TryParse(User.FindFirst("exp")?.Value, out var exp) || exp <= clock.GetUtcNow().ToUnixTimeSeconds())
            return Unauthorized();
        if (string.IsNullOrWhiteSpace(Owner)) return Forbid();
        var linked = await students.FetchAsync(Owner, ct);
        var eligible = linked.Where(s => !string.IsNullOrWhiteSpace(s.Id) &&
            (request.AllStudents || string.Equals(s.Id, request.StudentId, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (eligible.Length == 0) return Forbid();
        if (request.Tools.Any(t => ExamOperations.Find(t) != null) &&
            (eligible.Any(s => !Guid.TryParse(s.Id, out var id) || id == Guid.Empty) ||
             !ExamOperations.Eligible(await ExamStaffAsync(ct), Owner))) return Forbid();
        var grant = new McpGrants.Grant(request.ReplaceGrantId ?? Guid.NewGuid(), Owner,
            request.AllStudents ? "" : eligible[0].Id, Phone, request.Tools, request.Code[^4..], request.AllStudents);
        return await grants.ApproveAsync(request.Code, grant, request.ReplaceGrantId.HasValue, ct) ? Ok(new { grant.Id }) : Conflict();
    }

    [HttpGet("grants")]
    public async Task<IActionResult> ListAsync(CancellationToken ct) => Ok(new
    {
        enabled = Enabled,
        tools = catalog.Permissions,
        examOperations = ExamOperations.For(await ExamStaffAsync(ct), Owner),
        grants = (await grants.ListAsync(Owner, ct)).Select(g => new { g.Id, g.AllStudents, g.StudentId, g.Tools, g.DeviceSuffix, g.Pending })
    });

    [HttpDelete("grants/{id:guid}")]
    public async Task<IActionResult> RevokeAsync(Guid id, CancellationToken ct) => await grants.RevokeAsync(Owner, id, ct) ? NoContent() : NotFound();
}
