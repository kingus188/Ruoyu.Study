using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace WebApi.Tests;

public sealed class VocabularyFactory : CustomWebApplicationFactory
{
    public VocabularyHandler Handler { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("StudentVocabulary").ConfigurePrimaryHttpMessageHandler(() => Handler);
            services.AddHttpClient(WebApi.Services.StudentVocabularyProxyService.PhotoClientName).ConfigurePrimaryHttpMessageHandler(() => Handler);
        });
    }
}
