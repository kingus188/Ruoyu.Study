using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Controller.Base;

public abstract class RuoyuStudyStudentController : RuoyuStudentController
{
    protected async Task<IActionResult> UserStudentDbAsync(string studentId, UserStudentDbOperation<IActionResult> func)
    {
        return await UserStudentAsync(studentId, (userId, _) =>
        {
            var dbEngine = StudentDb.Get(studentId);
            return func(userId, dbEngine);
        });
    }

    protected async Task<IActionResult> MyStudentDbAsync(string studentId, StudentDbOperation<IActionResult> func)
    {
        return await MyStudentAsync(studentId, _ =>
        {
            var dbEngine = StudentDb.Get(studentId);
            return func(dbEngine);
        });
    }
}

public delegate T UserStudentDbOperation<T>(string userId, StudentDbEngine dbEngine);

public delegate T StudentDbOperation<T>(StudentDbEngine dbEngine);