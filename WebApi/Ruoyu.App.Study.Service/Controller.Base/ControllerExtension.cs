using Microsoft.AspNetCore.Mvc;
using Qz.Infra.WebApi.Controller.Base;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Controller.Base;

public static class ControllerExtension
{
    public static IContextualFunction<IActionResult> IfMyStudent(this ControllerBase controller, string studentId, 
        UserStudentDbEngineFunction<IActionResult> func)
    {
        return controller.IfMyStudent(studentId,
            (userId, stuEntity) =>
            {
                var dbEngine = StudentDb.Get(studentId);
                return func(userId, stuEntity, dbEngine);
            });
    }

    public static IContextualFunction<IActionResult> IfMyStudent(this ControllerBase controller, string studentId, 
        UserDbEngineFunction<IActionResult> func)
    {
        return controller.IfMyStudent(studentId,
            (userId, _, dbEngine) => func(userId, dbEngine));
    }

    public static IContextualFunction<IActionResult> IfMyStudent(this ControllerBase controller, string studentId, 
        Func<StudentDbEngine, IActionResult> func)
    {
        return controller.IfMyStudent(studentId,
            (_, dbEngine) => func(dbEngine));
    }

    public static IContextualFunction<bool> IfMyStudent(this ControllerBase controller, string studentId, 
        Func<StudentDbEngine, bool> func)
    {
        return controller.IfMyStudent(studentId,
            (_, _) =>
            {
                var dbEngine = StudentDb.Get(studentId);
                return func(dbEngine);
            });
    }
}

public delegate T UserStudentDbEngineFunction<out T>(string userId, StudentEntity student, StudentDbEngine dbEngine);

public delegate T UserDbEngineFunction<out T>(string userId, StudentDbEngine dbEngine);