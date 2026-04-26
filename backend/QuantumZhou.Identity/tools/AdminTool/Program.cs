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

        Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
        ApplicationConfiguration.Initialize();
        Application.Run(new LoginForm());
    }
}
