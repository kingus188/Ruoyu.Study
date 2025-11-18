using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Qz.Infra.GrpcBase.Client;
using Ruoyu.Study.Vocabulary.Contract.Protos;
using System;
using System.IO;
using System.Windows.Forms;

namespace Ruoyu.Study.Grpc.Vocabulary.Test
{
    static class Program
    {
        public static IServiceProvider? ServiceProvider { get; set; }

        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main()
        {
            // 配置应用程序设置
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 创建配置
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            // 创建服务容器
            var services = new ServiceCollection();

            // 添加配置
            services.AddSingleton<IConfiguration>(configuration);

            // 添加日志
            services.AddLogging(builder =>
            {
                builder.AddConfiguration(configuration.GetSection("Logging"));
                builder.AddConsole();
            });

            // 使用Qz.Infra.GrpcBase.Client配置gRPC客户端
            services.SetupGrpcClients(configuration);

            // 注册gRPC客户端（使用工厂模式）
            services.AddSingleton(provider =>
            {
                var factory = provider.GetRequiredService<IGrpcClientFactory>();
                return factory.Get<VocabularyGrpcService.VocabularyGrpcServiceClient>("vocabulary");
            });

            services.AddSingleton(provider =>
            {
                var factory = provider.GetRequiredService<IGrpcClientFactory>();
                return factory.Get<VocabularyBookGrpcService.VocabularyBookGrpcServiceClient>("vocabulary");
            });

            // 添加主窗体
            services.AddTransient<MainForm>();

            // 构建服务提供者
            ServiceProvider = services.BuildServiceProvider();

            // 运行应用程序
            Application.Run(ServiceProvider.GetRequiredService<MainForm>());
        }
    }
}