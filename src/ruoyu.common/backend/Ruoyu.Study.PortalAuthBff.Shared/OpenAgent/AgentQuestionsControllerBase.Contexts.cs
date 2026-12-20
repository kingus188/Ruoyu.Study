using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;

public abstract partial class AgentQuestionsControllerBase
{
    private AgentContextStore Contexts => HttpContext.RequestServices.GetRequiredService<AgentContextStore>();
    private static long Now => (DateTime.UtcNow.Ticks - DateTime.UnixEpoch.Ticks) / 10;
    private bool ContextValid() => HttpContext.Items[typeof(AgentContextStore.Grant)] is not string key
        || Contexts.Read(key)?.Revision == Request.Headers["X-Context-Revision"].ToString();

    public sealed record Selection(string? StudentId, int? Subject, bool Prefer);

    [HttpPost("selection")]
    public async Task<IActionResult> PublishAsync([FromBody] Selection choice, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var at = Now;
        if (!Contexts.Enabled || !gateway.Allowed(Account)
            || AgentContextStore.BrowserKey(Request, Account) is not { } key) return NotFound();
        if (User.FindFirstValue("client_id") != Contexts.Client || string.IsNullOrEmpty(Source())
            || !long.TryParse(User.FindFirstValue("exp"), out long expires)
            || !await EligibleAsync(Account, ct)) return Forbid();
        var selection = choice.StudentId == null ? null : await ResolveAsync(choice.StudentId, choice.Subject, ct);
        if (choice.StudentId != null && selection == null) return Forbid();
        var grant = Contexts.Publish(key, Account, Source(), DateTimeOffset.FromUnixTimeSeconds(expires),
            choice.Prefer ? selection?.ScopeId : null, at);
        if (grant == null) return Conflict();
        return Ok(new { contextId = selection == null ? null : AgentContextStore.Id(grant, selection.ScopeId) });
    }

    private sealed record Choice(string Id, string Student, int? Subject, string DisplayName);

    private async Task<List<Choice>> ChoicesAsync(AgentContextStore.Grant grant, CancellationToken ct)
    {
        var subjects = AssignedSubjects()?.Cast<int?>().ToArray() ?? [null];
        var students = await HttpContext.RequestServices.GetRequiredService<IStudentInfoFetcher>().FetchAsync(Account, ct);
        var choices = new List<Choice>();
        foreach (var student in students.Where(s => !string.IsNullOrWhiteSpace(s.Id)))
        foreach (int? subject in subjects)
        {
            var selection = gateway.Select(student, subject);
            var title = student.Name + (subject.HasValue ? " · " + SubjectConstants.DisplayNames[subject.Value] : "");
            choices.Add(new(AgentContextStore.Id(grant, selection.ScopeId), student.Id, subject, title));
        }
        return choices;
    }

    [AgentProvider]
    [HttpGet("contexts"), HttpGet("contexts/{contextId}"), HttpPost("contexts/{contextId}/activate")]
    [HttpPost("contexts/{contextId}/chat"), HttpPost("contexts/{contextId}/chat/stream")]
    [HttpPost("contexts/{contextId}/files"), HttpGet("contexts/{contextId}/files/{id}/download")]
    [HttpGet("contexts/{contextId}/conversations"), HttpGet("contexts/{contextId}/conversations/search")]
    [HttpGet("contexts/{contextId}/conversations/{id}"), HttpDelete("contexts/{contextId}/conversations/{id}")]
    [HttpGet("contexts/{contextId}/conversations/{id}/stream"), HttpPost("contexts/{contextId}/conversations/{id}/cancel")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> ContextAsync([FromRoute] string? contextId, [FromRoute] string? id, CancellationToken ct)
    {
        var at = Now;
        if (HttpContext.Items[typeof(AgentContextStore.Grant)] is not string key
            || Contexts.Read(key) is not { } grant || grant.Account != Account
            || User.FindFirstValue("client_id") != Contexts.Client || !gateway.Allowed(Account)
            || !await EligibleAsync(Account, ct)) return Forbid();
        if (Request.Query.Any(q => q.Value.Count != 1 || q.Key is not ("keyword" or "skip" or "conversationId"))
            || (id != null && !ValidId(id))) return BadRequest();
        var choices = await ChoicesAsync(grant, ct);
        var source = new { id = Contexts.Client, displayName = AssignedSubjects() == null ? "学生门户" : "教师门户" };
        object Describe(Choice c) => new { contextId = c.Id, c.DisplayName, source, agentId = gateway.Agent,
            grant.Revision, capabilities = new[] { "chat", "history", "files" } };
        if (contextId == null)
            return Ok(new { version = 1, grant.Preferred, grant.SelectedAt, items = choices.Select(Describe) });
        var choice = choices.FirstOrDefault(c => c.Id == contextId);
        if (choice == null || !ContextValid()) return Conflict();
        var route = ControllerContext.ActionDescriptor.AttributeRouteInfo!.Template!;
        string path = route.Split("{contextId}", StringSplitOptions.None)[^1].TrimStart('/')
            .Replace("{id}", id, StringComparison.Ordinal);
        if (path == "") return Ok(Describe(choice));
        if (path == "activate")
            return Contexts.Activate(key, grant.Revision, contextId, at) ? Ok(Describe(choice)) : Conflict();
        return await ExecuteAsync(path, choice.Student, choice.Subject, ct);
    }
}
