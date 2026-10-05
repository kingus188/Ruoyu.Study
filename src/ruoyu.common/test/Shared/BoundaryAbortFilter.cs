using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Ruoyu.Study.PortalBoundary.Tests;

public sealed class BoundaryAbortFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, proceed) =>
        {
            if (context.Request.Headers.ContainsKey("X-Boundary-Precancel")) context.RequestAborted = new CancellationToken(true);
            await proceed();
        });
        next(app);
    };
}
