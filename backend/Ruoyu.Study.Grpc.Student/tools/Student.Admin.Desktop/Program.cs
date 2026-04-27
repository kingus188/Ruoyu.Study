using System;
using System.Windows.Forms;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.Student.Admin.Desktop.Services;

namespace Ruoyu.Study.Student.Admin.Desktop;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        var serverAddress = configuration["Grpc:ServerAddress"] ?? "http://localhost:5005";

        using var service = new AdminStudentService();
        service.Connect(serverAddress);

        Application.Run(new MainForm(service));
    }
}
