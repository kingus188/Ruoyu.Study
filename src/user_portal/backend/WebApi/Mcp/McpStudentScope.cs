using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace WebApi.Mcp;

// Local to one authenticated HTTP request. Never cache a selection on the device or provider.
internal sealed class McpStudentScope(StudentInfo[] linked, bool allStudents, Func<StudentInfo, ProviderAccess> forLearner)
{
    internal const string ListName = "list_linked_students";

    internal ListToolsResult Describe(ListToolsResult result)
    {
        if (!allStudents) return result;
        for (var i = 0; i < result.Tools.Count; i++)
        {
            var tool = result.Tools[i];
            if (SkillDirectory.Fallback.Any(t => t.Name == tool.Name)) continue;
            var schema = JsonObject.Create(tool.InputSchema)!;
            schema["properties"] ??= new JsonObject();
            schema["properties"]!["studentId"] = new JsonObject
            {
                ["type"] = "string",
                ["description"] = "用 list_linked_students 查询学生编号。关联多名学生时必填，每次指定一名学生。"
            };
            if (linked.Length > 1)
            {
                schema["required"] ??= new JsonArray();
                schema["required"]!.AsArray().Add("studentId");
            }
            // SDK tools and provider schemas can be shared by different grants.
            result.Tools[i] = new Tool
            {
                Name = tool.Name, Title = tool.Title, Description = tool.Description, Annotations = tool.Annotations,
                InputSchema = JsonSerializer.SerializeToElement(schema), OutputSchema = tool.OutputSchema,
                Icons = tool.Icons, Meta = tool.Meta
            };
        }
        result.Tools.Add(new Tool
        {
            Name = ListName, Title = "关联学生",
            Description = "列出授权账号当前关联的学生姓名和编号。查询多名学生时，按编号分别调用相应工具。",
            Annotations = new ToolAnnotations { ReadOnlyHint = true, DestructiveHint = false, OpenWorldHint = false },
            InputSchema = JsonSerializer.SerializeToElement(new { type = "object", properties = new { }, additionalProperties = false })
        });
        return result;
    }

    internal CallToolResult? Bind(HttpContext http, CallToolRequestParams call)
    {
        var args = call.Arguments;
        if (call.Name == ListName)
        {
            if (!allStudents || args is { Count: > 0 } || call.Meta?.ContainsKey("ruoyu.study/release") == true)
                return Error("Tool access denied.");
            var students = linked.Select(s => new { studentId = s.Id, name = s.Name });
            return new CallToolResult { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(students) }] };
        }
        if (SkillDirectory.Fallback.Any(t => t.Name == call.Name)) return null;

        var learner = linked.Length == 1 ? linked[0] : null;
        if (args != null)
        {
            if (args.Keys.Any(k => k != "studentId" && k.Equals("studentId", StringComparison.OrdinalIgnoreCase)))
                return Error("Invalid studentId.");
            if (args.TryGetValue("studentId", out var id))
            {
                if (!allStudents || id.ValueKind != JsonValueKind.String) return Error("Invalid studentId.");
                learner = linked.FirstOrDefault(s => s.Id == id.GetString());
                if (learner == null) return Error("Student access denied.");
                args.Remove("studentId");
            }
        }
        if (learner == null) return Error("Choose one studentId from list_linked_students for this call.");
        var access = forLearner(learner);
        http.Features.Set(learner);
        http.Features.Set(access.Grant);
        http.Features.Set(access);
        return null;
    }

    private static CallToolResult Error(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
}
