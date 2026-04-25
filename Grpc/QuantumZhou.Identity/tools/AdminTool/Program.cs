using System;
using System.Windows.Forms;
using AdminTool.Configuration;
using AdminTool.Forms;

namespace AdminTool;

static class Program
{
    public static AppSettings Settings { get; set; } = null!;

    [STAThread]
    static void Main()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

        Settings = SettingsManager.Load();

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new LoginForm());
    }
}
