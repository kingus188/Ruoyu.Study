using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public static class EmendaHttpClientExtensions
{
    public static IServiceCollection AddEmendaHttpClient(this IServiceCollection services, IConfiguration configuration)
    {
        var options = new EmendaServiceOptions();
        configuration.GetSection(EmendaServiceOptions.SectionName).Bind(options);
        options.Validate();
        var signer = new EmendaStudentAssertionSigner(options);
        services.AddSingleton<EmendaStudentAssertionSigner>(_ => signer);
        services.AddSingleton(options);
        services.AddTransient<WorksheetOutcomeReader>();
        services.AddHttpClient<EmendaAnalysisClient>(client => { client.MaxResponseContentBufferSize = 2 * 1024 * 1024; client.Timeout = TimeSpan.FromSeconds(120); })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<IEmendaHttpClient, EmendaHttpClient>(client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        }).RemoveAllLoggers();
        return services;
    }
}
