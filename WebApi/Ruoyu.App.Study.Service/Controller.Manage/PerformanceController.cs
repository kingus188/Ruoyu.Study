using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Auth.WebApi.Controller.Base;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.Service.Convertor;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Study.Database.Extension;
using Ruoyu.Infrastructure.Study.Model;

namespace Ruoyu.App.Study.Service.Controller.Manage;

[ApiController]
[Route("System/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = DefaultApiRoles.Administrator)]
public class PerformanceController : ControllerBase
{
    [HttpGet]
    [Route("Subject")]
    public string[] GetSubjectList()
    {
        return Enum.GetNames(typeof(EnumSubject));
    }

    [HttpPost]
    [Route("Add")]
    public string Add([FromBody] AddPerformanceDto request)
    {
        return this.StringResponse(() =>
        {
            var entity = request.ToEntity();
            entity.Id = PerformanceService.GenerateId();
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Insert(entity);
        });
    }

    [HttpPost]
    [Route("Delete")]
    public string Delete([FromBody] DeletePerformanceDto request)
    {
        return this.StringResponse(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .DeletePerformance(request.PerformanceId);
        });
    }

    [HttpPost]
    [Route("Update")]
    public string Update([FromBody] UpdatePerformanceDto request)
    {
        return this.StringResponse(() =>
        {
            ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId)
                .Update(request.ToEntity());
        });
    }

    [HttpPost]
    [Route("Query")]
    public List<PerformanceDto> Query([FromBody] QueryPerformanceDto request)
    {
        var engine = ServiceEnv.GetRuoyuStudyDbEngine(request.StudentId);
        return engine.GetPerformances(request.Begin, request.End, (EnumSubject)request.Subject)
            .Select(p => p.ToDto()).ToList();
    }

    [HttpGet]
    [Route("DownImage")]
    public void DownImage(string fileName)
    {
        var path = AppDomain.CurrentDomain.BaseDirectory;
        TransImage(Path.Combine(path, fileName));
    }

    protected void TransImage(string fullName)
    {
        var fileInfo = new FileInfo(fullName);
        //为了确保不会误删文件，API请求和返回时保留日期，在传递文件时去掉日期格式
        string oldFileName = fileInfo.Name;
        //必须确保文件名是“文件名 日期.扩展名"格式;
        int splitIndex = oldFileName.LastIndexOf(' ');
        if (splitIndex == -1) splitIndex = oldFileName.Length;
        string preFileName = oldFileName.Substring(0, splitIndex).Trim();
        string newFileName = $"{preFileName} {DateTime.UtcNow:yyyyMMdd}{fileInfo.Extension}";
        FileStream fs = new FileStream(fullName, FileMode.Open, FileAccess.Read);
        BinaryReader br = new BinaryReader(fs);
        byte[] image = br.ReadBytes((int)fs.Length);

        using (var stream = new MemoryStream(image))
        {
            var context = this.HttpContext;
            var response = context.Response;
            //response.ContentType = "application/vnd.ms-excel";
            response.Headers.Add("Content-Disposition", string.Format("attachment;filename={0}", newFileName));
            //可以解决中文异常问题，但导出的文件名变成了API的方法名response.Headers.Add("Content-Disposition", HttpUtility.UrlEncode(string.Format("attachment;filename={0}", newFileName)));
            response.Headers.Add("Content-Length", stream.ToArray().Length.ToString());
            response.Body.WriteAsync(stream.ToArray());
            //response.Body.Flush();
            response.Body.Close();
        }
    }
}