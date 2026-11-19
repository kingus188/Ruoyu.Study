using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Ruoyu.Study.MistakeUploadBff.Shared;

namespace WebApi.Services;

/// <summary>Retire legacy learner mistake writes only on the student Portal.</summary>
internal sealed class StudentUploadRoutes : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            var retired = controller.Actions.Where(action =>
                (action.ActionMethod.DeclaringType == typeof(ImageUploadController)
                    && action.ActionMethod.Name == nameof(ImageUploadController.Upload))
                || (action.ActionMethod.DeclaringType == typeof(UploadRecordController)
                    && action.ActionMethod.Name is nameof(UploadRecordController.AppendImages)
                        or nameof(UploadRecordController.ResubmitUploadRecord))).ToList();
            foreach (var action in retired)
                controller.Actions.Remove(action);
        }
    }
}
