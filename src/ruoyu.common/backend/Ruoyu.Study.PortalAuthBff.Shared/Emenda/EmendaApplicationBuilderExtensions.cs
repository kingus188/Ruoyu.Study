using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

public static class EmendaApplicationBuilderExtensions
{
    public static IApplicationBuilder UseEmendaNoStore(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/api/emenda"))
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
        }
        await next();
    });
}
