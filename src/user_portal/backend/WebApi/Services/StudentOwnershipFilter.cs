using System.Reflection;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Primitives;
using Ruoyu.Study.MistakeUploadBff.Shared;

namespace WebApi.Services;

/// <summary>
/// User Portal ownership boundary for the controllers discovered from
/// Ruoyu.Study.MistakeUploadBff.Shared. The shared controllers trust the per-request
/// studentId so staff portals can act for any student; in User Portal that value must
/// belong to the authenticated account.
/// Every action from the shared assembly is denied unless it carries a studentId the
/// account may access, except the explicitly exempt student-independent actions.
/// The verified canonical ID replaces the query value and the bound body value before
/// the action runs, so the controller forwards only the verified ID.
/// </summary>
public sealed class StudentOwnershipFilter : IAsyncActionFilter
{
    internal const string StudentIdField = "studentId";
    private const string StudentIdProperty = "StudentId";

    private static readonly Assembly SharedUploadAssembly = typeof(UploadRecordController).Assembly;

    // Actions that are not bound to a student: anonymous presigned-image redirects and
    // upload-part staging. Any other shared action requires a verified studentId.
    private static readonly HashSet<(Type Controller, string Action)> ExemptActions = new()
    {
        (typeof(ImageUploadController), nameof(ImageUploadController.GetImage)),
        (typeof(ImageUploadController), nameof(ImageUploadController.UploadPart)),
    };

    private readonly StudentAuthorizationService _studentAuthorization;

    public StudentOwnershipFilter(StudentAuthorizationService studentAuthorization)
    {
        _studentAuthorization = studentAuthorization;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor descriptor
            || descriptor.ControllerTypeInfo.Assembly != SharedUploadAssembly
            || ExemptActions.Contains((descriptor.ControllerTypeInfo.AsType(), descriptor.MethodInfo.Name)))
        {
            await next();
            return;
        }

        var request = context.HttpContext.Request;
        var queryValues = request.Query[StudentIdField];
        if (queryValues.Count > 1)
        {
            context.Result = StudentAuthorizationService.StudentForbidden();
            return;
        }

        var queryStudentId = queryValues.Count == 1 ? queryValues[0] : null;
        var bodyTargets = FindBodyStudentIdTargets(context.ActionArguments.Values);
        var bodyStudentIds = bodyTargets
            .Select(target => target.Property.GetValue(target.Instance) as string)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Two different students in one request cannot be authorized as one subject.
        if (bodyStudentIds.Count > 1
            || bodyStudentIds.Count == 1 && !string.IsNullOrWhiteSpace(queryStudentId)
                && !string.Equals(bodyStudentIds[0], queryStudentId, StringComparison.OrdinalIgnoreCase))
        {
            context.Result = StudentAuthorizationService.StudentForbidden();
            return;
        }

        var requestedStudentId = string.IsNullOrWhiteSpace(queryStudentId)
            ? bodyStudentIds.FirstOrDefault()
            : queryStudentId;

        if (string.IsNullOrWhiteSpace(requestedStudentId))
        {
            context.Result = StudentAuthorizationService.StudentForbidden();
            return;
        }

        var canonicalStudentId = await _studentAuthorization.ValidateAsync(
            context.HttpContext.User, requestedStudentId, context.HttpContext.RequestAborted);
        if (canonicalStudentId == null)
        {
            context.Result = StudentAuthorizationService.StudentForbidden();
            return;
        }

        if (!string.IsNullOrWhiteSpace(queryStudentId))
        {
            var query = request.Query.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            query[StudentIdField] = new StringValues(canonicalStudentId);
            request.Query = new QueryCollection(query);
        }

        foreach (var target in bodyTargets)
        {
            if (!string.IsNullOrWhiteSpace(target.Property.GetValue(target.Instance) as string))
                target.Property.SetValue(target.Instance, canonicalStudentId);
        }

        await next();
    }

    private static List<(object Instance, PropertyInfo Property)> FindBodyStudentIdTargets(IEnumerable<object?> arguments)
    {
        var targets = new List<(object Instance, PropertyInfo Property)>();
        foreach (var argument in arguments)
        {
            if (argument == null || argument is string) continue;
            var property = argument.GetType().GetProperty(StudentIdProperty, BindingFlags.Public | BindingFlags.Instance);
            if (property is { CanRead: true, CanWrite: true } && property.PropertyType == typeof(string))
                targets.Add((argument, property));
        }
        return targets;
    }
}
