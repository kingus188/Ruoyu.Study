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
        Settings = SettingsManager.Load();

        ApplicationConfiguration.Initialize();
        Application.Run(new LoginForm());
    }
}
