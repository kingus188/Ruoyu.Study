using Microsoft.AspNetCore.Mvc;
using Qz.Infra.Auth.TokenBearer.ClaimExt;
using Ruoyu.Domain;
using Ruoyu.Infrastructure.Database.Entity;

namespace Ruoyu.App.Study.Service.Controller;

public class AllUserControllerBase : ControllerBase
{
    protected async Task<IActionResult> DoIfMyStudent(string studentId, Func<StudentEntity, IActionResult> func)
    {
        var checkRet = await UserInfoService.ContainsStudentAsync(User.GetUserId(), studentId);
        if (!checkRet.Item1)
        {
            return Forbid();
        }

        try
        {
            return func(checkRet.Item2);
        }
        catch
        {
            return StatusCode(500);
        }
    }
}