using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qz.Infra.GrpcBase.Client;
using System;
using System.Windows.Forms;

namespace TestWinform;

internal static class Program
{
    internal static IServiceProvider ServiceProvider { get; private set; }

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // 设置 DPI 和字体缩放
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // 配置服务容器
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true).Build();

        services.SetupGrpcClients(configuration);

        // 构建服务提供者
        ServiceProvider = services.BuildServiceProvider();

        Application.Run(new Form1());
    }
}