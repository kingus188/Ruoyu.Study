using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.TokenBearer.ClaimExt;
using Ruoyu.App.Service.Roles;
using Ruoyu.Infrastructure.Study.Tools;

namespace Ruoyu.App.Study.Service.Controller;

[ApiController]
[Route("[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = RuoyuRoles.AllUser)]
public class TrainingController : ControllerBase
{
    /// <summary>
    /// 上传图片并生成缩略图的Base64字符串
    /// </summary>
    /// <param name="file">上传的图片文件</param>
    /// <param name="sequence">客户端指定的文件序号</param>
    /// <returns>包含缩略图Base64字符串和文件序号的对象</returns>
    [HttpPost]
    [Route("Upload")]
    public async Task<IActionResult> Upload(IFormFile file, string sequence)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest("请选择一张图片进行上传");
        }

        // 检查是否为图片
        if (!file.ContentType.StartsWith("image/"))
        {
            return BadRequest("只能上传图片文件");
        }

        try
        {
            // 创建目标路径
            var uploadsPath = GetUploadFolder(User.GetUserId());

            // 构建文件完整路径
            var fileName = $"{sequence}.dat";
            var filePath = Path.Combine(uploadsPath, fileName);

            // 将原始文件保存到指定目录
            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // 返回缩略图的Base64字符串
            var thumbnail = await ThumbnailImage.GetBase64(file.OpenReadStream());
            
            return Ok(new
            {
                ThumbnailBase64 = thumbnail,
                Sequence = sequence,
                File = fileName
            });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, $"图片上传失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取指定文件名的图片的Base64编码字符串
    /// </summary>
    /// <param name="filename">要获取的图片文件名</param>
    /// <returns>图片的Base64编码字符串</returns>
    [HttpGet("{filename}")]
    public IActionResult GetImageBase64(string filename)
    {
        var path = Path.Combine(GetUploadFolder(User.GetUserId()), filename);

        if (!System.IO.File.Exists(path))
        {
            return NotFound("文件不存在");
        }

        var fileBytes = System.IO.File.ReadAllBytes(path);
        var base64 = Convert.ToBase64String(fileBytes);

        return Ok(base64);
    }

    private static string GetUploadFolder(string userId)
    {
        var uploadPath = Path.Combine(ServiceEnv.DataPath, "tmp", userId, "upload");
        Directory.CreateDirectory(uploadPath);
        return uploadPath;
    }
}