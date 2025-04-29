using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Controller.Base;

public abstract class RuoyuStudyStudentController : RuoyuStudentController
{
    protected async Task<IActionResult> UserStudentDbEntityAsync(string studentId, UserStudentDbEntityOperation<IActionResult> func)
    {
        return await UserStudentAsync(studentId, (userId, stuEntity) =>
        {
            var dbEngine = StudentDb.Get(studentId);
            return func(userId, stuEntity, dbEngine);
        });
    }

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

public delegate T UserStudentDbEntityOperation<out T>(string userId, StudentEntity student, StudentDbEngine dbEngine);

public delegate T UserStudentDbOperation<out T>(string userId, StudentDbEngine dbEngine);

public delegate T StudentDbOperation<out T>(StudentDbEngine dbEngine);