using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qz.Infra.Auth.WebApi;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Qz.Infra.WebApi;
using Ruoyu.App.Service;
using Ruoyu.App.Study.Service;
using Ruoyu.App.Study.Service.Background;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Model;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Ruoyu.Distribution.WebApi;

public class Startup
{
    public Startup(IConfiguration configuration)
    {
        Configuration = configuration;
    }

    public IConfiguration Configuration { get; }

    // This method gets called by the runtime. Use this method to add services to the container.
    // For more information on how to configure your application, visit https://go.microsoft.com/fwlink/?LinkID=398940
    public void ConfigureServices(IServiceCollection services)
    {
        var dataPath = Configuration.GetEncryptedValue("DataPath", "Value");
        ServiceEnv.SetDataFolder(dataPath);
        var executor = new SQLiteExecutor(dataPath, "User.db");
        var studyDbEngine = new StudyDbEngine(executor);
        DbContainer.Add(studyDbEngine);

        services
            .AddWebApi()
            .AddRuoyuService(Configuration, EnumSubjectExt.ToDictionary, executor)
            .AddHostedService<MyBackgroundService>();

        services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            });
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }

        app.UseRouting();

        app.UseWebApi(Configuration).UseAuthService(); // must put between UseRouting and UseEndpoints.

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });
    }
}