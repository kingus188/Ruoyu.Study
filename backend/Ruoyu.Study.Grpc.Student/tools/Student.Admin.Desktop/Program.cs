using System;
using System.Windows.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.Student.Admin.Desktop.Services;
using Ruoyu.Study.Student.Database;

namespace Ruoyu.Study.Student.Admin.Desktop;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        var services = new ServiceCollection();

        services.AddDbContext<StudentDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("StudentDb");
            options.UseNpgsql(connectionString);
        });

        services.AddScoped<AdminStudentService>();

        var serviceProvider = services.BuildServiceProvider();

        Application.Run(new MainForm(serviceProvider.GetRequiredService<AdminStudentService>()));
    }
}
