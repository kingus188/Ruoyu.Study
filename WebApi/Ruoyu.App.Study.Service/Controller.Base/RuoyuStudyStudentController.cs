using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Controller.Base;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Infrastructure.Study.Database;

namespace Ruoyu.App.Study.Service.Controller.Base;

public abstract class RuoyuStudyStudentController : RuoyuStudentController
{
    protected async Task<IActionResult> DoIfMyStudent(string studentId, Func<StudentDbEngine, IActionResult> func)
    {
        return await DoIfMyStudent(studentId, () =>
        {
            var dbEngine = StudentDb.Get(studentId);
            return func(dbEngine);
        });
    }

    protected async Task<IActionResult> DoIfMyStudent(string studentId, Func<StudentDbEngine, bool> func)
    {
        return await DoIfMyStudent(studentId, () =>
        {
            var dbEngine = StudentDb.Get(studentId);
            return func(dbEngine);
        });
    }
}