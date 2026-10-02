using Microsoft.AspNetCore.Http;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

internal sealed class SourceFrozenHttpFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try { return await next(context); }
        catch (SourceFrozenException)
        { return Results.Json(new { success = false, errorKind = "source_frozen", message = "Source content is frozen." }, statusCode: 409); }
    }
}
