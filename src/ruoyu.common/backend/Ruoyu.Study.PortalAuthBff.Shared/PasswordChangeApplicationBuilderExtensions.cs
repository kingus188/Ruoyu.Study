using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;

namespace Ruoyu.Study.PortalAuthBff.Shared;

public static class PasswordChangeApplicationBuilderExtensions
{
    // Install after routing and before authentication/authorization to include early failures.
    public static IApplicationBuilder UsePasswordChangeNoStore(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?
                .ControllerTypeInfo.AsType() == typeof(PasswordChangeController))
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
            await next(context);
        });
}
