using Qz.Infra.Auth.WinForms.Base;
using Ruoyu.Study.Client.Controls;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client;

internal static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);

        var loginForm = new LoginForm();
        loginForm.Text = @"µÇÂ¼";
#if DEBUG
        loginForm.ServerAddress = "https://test.jz.quantumzhou.com/api";
        //loginForm.ServerAddress = "http://localhost:8001";
        loginForm.SetDefaultValue("TestTeacher", "qwe123");
        //loginForm.SetDefaultValue("Parent", "qwe123");
#else
            loginForm.ServerAddress = "https://jz.quantumzhou.com/api";
            loginForm.SetDefaultValue("ÓÃ»§Ãû", "ÃÜÂë", false);
            loginForm.DisableServerAddress();
#endif
        loginForm.DisableLoginMethod();
        loginForm.CheckApiVersion = "1.0.0";
        if (loginForm.ShowDialog() != DialogResult.OK) 
        { 
            return; 
        }

        var mainForm = new MainForm();
        mainForm.DisableTokenMenu();
        mainForm.SetTitle("JZ");
#if !DEBUG
            mainForm.WindowState = FormWindowState.Maximized;
#endif
        mainForm.OnGetControl += role =>
        {
            var ret = new Dictionary<string, Control>();
            var uclMain = new UclMain();
            uclMain.Init(mainForm.LoginStatus);
            ret.Add(role, uclMain);
            return ret;
        };
        Application.Run(mainForm);
    }
}