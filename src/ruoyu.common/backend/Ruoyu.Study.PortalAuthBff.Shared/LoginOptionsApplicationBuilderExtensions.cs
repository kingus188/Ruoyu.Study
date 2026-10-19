using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Ruoyu.Study.PortalAuthBff.Shared.Controllers;

namespace Ruoyu.Study.PortalAuthBff.Shared;

public static class LoginOptionsApplicationBuilderExtensions
{
    // Install after routing and before authentication/authorization to cover early responses.
    public static IApplicationBuilder UseLoginOptionsNoStore(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?
                .ControllerTypeInfo.AsType() == typeof(LoginOptionsController))
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
            await next(context);
        });
}
