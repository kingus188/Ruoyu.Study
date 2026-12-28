using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ruoyu.Study.MistakeUploadBff.Shared;
using Ruoyu.Study.MistakeUploadBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;
using WebApi.Controllers;

namespace WebApi.Mcp;

internal sealed class StudentTools(PortalQuery query)
{
    [McpServerTool(Name = "get_learning_clock", Title = "学习日期和时区", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询平台当前时间、学习日期和时区偏移分钟数。")]
    public Task<CallToolResult> GetLearningClockAsync(CancellationToken ct) =>
        query.ReadAsync<LearningClockController>(ct, c => Task.FromResult(c.Get()));

    [McpServerTool(Name = "get_student_profile", Title = "姓名和年级", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查看本次授权学生的姓名、年级及年级编号。")]
    public Task<CallToolResult> GetStudentProfileAsync(CancellationToken ct) =>
        Task.FromResult(query.Json(new { query.Learner.Name, query.Learner.Grade, query.Learner.GradeName }));

    [McpServerTool(Name = "list_open_subjects", Title = "已开通学科", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询学生已开通的学科及编号。")]
    public Task<CallToolResult> ListOpenSubjectsAsync(CancellationToken ct) =>
        query.ReadAsync<StudentController>(ct, c => c.GetOpenSubjects(ct));

    [McpServerTool(Name = "get_study_options", Title = "学科、年级与状态编号", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("查询学科、年级、分类、审核和上传状态的编号与名称。")]
    public Task<CallToolResult> GetStudyOptionsAsync(CancellationToken ct) =>
        query.ReadAsync<EnumOptionsController>(ct, c => Task.FromResult(c.GetAll()));

    [McpServerTool(Name = "list_uploads", Title = "上传记录和图片链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("分页查看上传记录、状态、评语和图片链接。")]
    public Task<CallToolResult> ListUploadsAsync(CancellationToken ct, int page = 1, int pageSize = 10)
    {
        if (page < 1 || pageSize is < 1 or > 50) throw new McpException("Invalid page or page size.");
        return query.ReadAsync<UploadRecordController>(ct, c => c.PendingList(ct), ("page", page), ("pageSize", pageSize));
    }

    [McpServerTool(Name = "get_upload", Title = "上传详情和图片链接", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按上传记录编号查看详情、退回原因和图片链接。")]
    public Task<CallToolResult> GetUploadAsync(CancellationToken ct, Guid id) =>
        query.ReadAsync<UploadRecordController>(ct, c => c.GetUploadRecord(id.ToString(), ct));

    [McpServerTool(Name = "check_upload_images", Title = "查询图片是否上传过", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按图片哈希值查询当前学生已有的上传记录编号和上传时间。")]
    public Task<CallToolResult> CheckUploadImagesAsync(CancellationToken ct, string[] hashes)
    {
        if (hashes is not { Length: >= 1 and <= 50 } || hashes.Any(string.IsNullOrWhiteSpace))
            throw new McpException("Invalid image hashes.");
        var request = new CheckImagesRequest { StudentId = query.StudentId, ImageHashes = [.. hashes] };
        return query.ReadAsync<ImageUploadController>(ct, c => c.CheckImages(request, ct));
    }

    [McpServerTool(Name = "get_upload_statuses", Title = "批量查询上传状态", ReadOnly = true, Destructive = false, OpenWorld = false)]
    [Description("按上传记录编号查询状态，每次最多 50 条。")]
    public Task<CallToolResult> GetUploadStatusesAsync(CancellationToken ct, Guid[] ids)
    {
        if (ids is not { Length: >= 1 and <= 50 } || ids.Contains(Guid.Empty)) throw new McpException("Invalid upload IDs.");
        var request = new BatchStatusRequest { Ids = ids.Select(id => id.ToString()).ToList() };
        return query.ReadAsync<UploadRecordController>(ct, c => c.BatchStatus(request, ct));
    }
}
