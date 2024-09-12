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
    
    [HttpPost]
    [Route("UploadTest")]
    public async Task<IActionResult> UploadTest(UploadImageDto request)
    {
        if (request == null || string.IsNullOrEmpty(request.ImageData) || string.IsNullOrEmpty(request.Sequence))
        {
            return BadRequest("Image data and sequence cannot be null or empty.");
        }

        try
        {
            // 解码Base64字符串
            byte[] imageData;
            int indexBase64 = request.ImageData.IndexOf("base64,");
            if (indexBase64 != -1)
            {
                string imageStr = request.ImageData.Substring(indexBase64 + 7);
                imageData = System.Convert.FromBase64String(imageStr);
            }
            else
            {
                imageData = Convert.FromHexString(request.ImageData);
            }

            // 创建目标路径
            var uploadsPath = GetUploadFolder(User.GetUserId());

            // 构建文件完整路径
            var fileName = $"{request.Sequence}.dat";
            var filePath = Path.Combine(uploadsPath, fileName);

            // 将图片保存到文件系统
            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await stream.WriteAsync(imageData, 0, imageData.Length);
            }

            return Ok(new
            {
                request.Sequence,
                File = fileName
            });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, $"图片上传失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取临时上传文件中指定文件名的图片的Base64编码字符串
    /// </summary>
    /// <param name="filename">要获取的图片文件名</param>
    /// <returns>图片的Base64编码字符串</returns>
    [HttpGet("GetUploaded")]
    public IActionResult GetUploadedImageBase64(string filename)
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

    /// <summary>
    /// 提交当前已经临时上传的所有答卷图片和对应信息
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    [HttpPost("Commit")]
    public IActionResult Commit([FromBody] List<TrainingDataDto> request)
    {
        foreach (var data in request)
        {
            Console.WriteLine($"{data.Filename} {data.Code} {data.Duration} {data.ToString}");
        }
        return Ok("Commit success");
    }

    /// <summary>
    /// 获取提交时间小于参数的最多5条历史提交记录
    /// </summary>
    /// <param name="timestamp"></param>
    /// <returns></returns>
    [HttpGet("GetLog")]
    public IActionResult GetLog(long timestamp)
    {
        var oneDay = new List<TrainingDataDto>
        {
            new TrainingDataDto
            {
                Filename = "1111",
                Code = "1111",
                Duration = new TimeSpan(0, 1, 11),
                Score = 100,
                ThumbnailBase64 = ThumbnailSample
            },
            new TrainingDataDto
            {
                Filename = "2222",
                Code = "2222",
                Duration = new TimeSpan(0, 2, 22),
                Score = 100,
                ThumbnailBase64 = ThumbnailSample
            }
        };

        var result = new List<List<TrainingDataDto>>
        {
            oneDay,
            oneDay
        };

        return Ok(result);
    }

    /// <summary>
    /// 根据历史提交记录中的文件名，获取对应文件的Base64字符串
    /// </summary>
    /// <param name="filename"></param>
    /// <returns></returns>
    [HttpGet("GetCommitted")]
    public IActionResult GetCommittedImageBase64(string filename)
    {
        return Ok(ThumbnailSample);
    }

    private const string ThumbnailSample =
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAACXBIWXMAAAsTAAALEwEAmpwYAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAEUSURBVHhe7Z07du4FQRDFBQdEYhQgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhIgIoLJhI";

    private static string GetUploadFolder(string userId)
    {
        var uploadPath = Path.Combine(ServiceEnv.DataPath, "tmp", userId, "upload");
        Directory.CreateDirectory(uploadPath);
        return uploadPath;
    }
}

public class UploadImageDto
{
    public string ImageData { get; set; }

    public string Sequence { get; set; }
}

public class TrainingDataDto
{
    public string Filename { get; set; }
    public string Code { get; set; }
    public TimeSpan Duration { get; set; }
    public int Score { get; set; }
    /// <summary>
    /// 提交数据不需要此属性，供查询Log返回缩略图
    /// </summary>
    public string ThumbnailBase64 { get; set; }
}