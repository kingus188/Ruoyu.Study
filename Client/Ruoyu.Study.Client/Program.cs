using Qz.Infra.Auth.WebApi.Client.Dto;
using Qz.Infra.Auth.WinForms.Base;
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

        var signInForm = new SignInForm();
        signInForm.Text = @"登录";
#if DEBUG
        signInForm.ServerAddress = "https://jz.quantumzhou.com/api";
        signInForm.ServerAddress = "https://test.jz.quantumzhou.com/api";
        //signInForm.ServerAddress = "http://localhost:8001";
        signInForm.SetDefaultUserInfo("TestTeacher", "qwe123");
        signInForm.SetDefaultUserInfo("Parent", "qwe123");
#else
        signInForm.ServerAddress = "https://jz.quantumzhou.com/api";
        signInForm.DisableServerAddress();
#endif
        signInForm.DisableSignInMethod();
        signInForm.CheckApiVersion = "1.0.0";

        if (signInForm.Execute() == false) 
        { 
            return; 
        }

        var mainForm = new MainForm();
        mainForm.Init(signInForm.UserStatus);
        mainForm.DisableTokenMenu();
        mainForm.SetTitle("JZ");
        mainForm.Version = "1.0.0";
#if !DEBUG
            mainForm.WindowState = FormWindowState.Maximized;
#endif
        mainForm.OnGetControl += role => GetControls(role, signInForm.UserStatus);
        Application.Run(mainForm);
    }

    private static Dictionary<string, Control> GetControls(string role, UserStatus userStatus)
    {
        var ret = new Dictionary<string, Control>();
        var uclMain = new UclMain();
        uclMain.Init(userStatus);
        ret.Add(role, uclMain);
        return ret;
    }
}