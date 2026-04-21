using System;
using System.Windows.Forms;
using AdminTool.Forms;
using Microsoft.Extensions.Configuration;

namespace AdminTool;

static class Program
{
    public static IConfiguration Configuration { get; private set; } = null!;

    [STAThread]
    static void Main()
    {
        Configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        ApplicationConfiguration.Initialize();
        Application.Run(new LoginForm());
    }
}
