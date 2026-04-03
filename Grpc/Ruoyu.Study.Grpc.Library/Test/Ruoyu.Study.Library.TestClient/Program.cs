using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Library.TestClient;

static class Program
{
    internal static IServiceProvider ServiceProvider { get; private set; } = null!;

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // 设置 DPI 感知模式
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            // 配置服务
            var services = new ServiceCollection();
            var configuration = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
                .Build();

            // 注册日志
            services.AddLogging(builder =>
            {
                builder.AddConsole();
                builder.AddConfiguration(configuration.GetSection("Logging"));
            });

            // 设置 gRPC 客户端
            services.SetupGrpcClients(configuration);

            // 注册主窗体
            services.AddTransient<LibraryTestClientForm>();

            // 构建服务提供者
            ServiceProvider = services.BuildServiceProvider();

            // 运行主窗体
            var mainForm = ServiceProvider.GetRequiredService<LibraryTestClientForm>();
            Application.Run(mainForm);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"应用程序启动失败:\n{ex.Message}", "错误", 
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}