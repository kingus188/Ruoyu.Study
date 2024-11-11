using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qz.Infra.Auth.UserDb;
using Qz.Infra.Auth.WebApi.Service;
using Qz.Infra.Auth.WebApi.UserPwd.Service.Database;
using Qz.Infra.Database;
using Qz.Infra.Database.SQLite;
using Ruoyu.App.Service;
using Ruoyu.App.Study.Service;
using Ruoyu.App.Study.Service.Background;
using Ruoyu.Infrastructure.Database;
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
        var dataPath = Configuration.GetSection("DataPath").GetValue<string>("Value");
        ServiceEnv.DataFolder = dataPath;
        
        var executor = new SQLiteExecutor(dataPath, "User.db");

        var tables = UserPwdDatabase.Tables;
        var dbEngine = new RuoyuDbEngine(executor, tables);
        DbContainer.Add(nameof(UserDbEngine), dbEngine);
        DbContainer.Add(nameof(RuoyuDbEngine), dbEngine);

        var studyDbEngine = new RuoyuStudyDbEngine(executor);
        DbContainer.Add(studyDbEngine);

        services.AddMyApi(Configuration, EnumSubjectExt.ToDictionary);

        services.AddHostedService<MyBackgroundService>();

        services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            });

#if DEBUG
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1.0",
                new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Ruoyu API", Version = "v1.0" });
        });
#endif
    }

    // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }

#if DEBUG
        app.UseCors(cors =>
            cors.WithOrigins("http://localhost:3000").AllowCredentials().AllowAnyMethod().AllowAnyHeader());

        app.UseSwagger();
        app.UseSwaggerUI(c => { c.SwaggerEndpoint("/swagger/v1.0/swagger.json", "Ruoyu API"); });
#endif

        app.UseRouting();

        app.UseAuthService(); // must put between UseRouting and UseEndpoints.

        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });
    }
}