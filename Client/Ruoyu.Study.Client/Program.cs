using Qz.Infra.Auth.WebApi.Client.Dto;
using Qz.Infra.Auth.WinForms.Base;
using Ruoyu.Study.Client.Controls;

namespace Ruoyu.Study.Client
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            var loginForm = new LoginForm();
#if DEBUG
            loginForm.SetServerAddress("https://test.jz.quantumzhou.com/api");
            loginForm.Init("admin", "123456");
#else
            loginForm.SetServerAddress("https://jz.quantumzhou.com/api", false);
#endif
            loginForm.SwitchLoginMethod = false;
            loginForm.ApiVersion = "1.0.0";
            if (loginForm.ShowDialog() == DialogResult.OK)
            {
                var mainForm = new MainForm();
                mainForm.DisableTokenMenu();
                mainForm.WindowState = FormWindowState.Maximized;
                mainForm.SetTitle("JZ");
                mainForm.FuncGetTabControls = role =>
                {
                    var ret = new Dictionary<string, Control>();
                    var uclMain = new ucl_Main();
                    uclMain.Init(mainForm.LoginStatus);
                    ret.Add("main", uclMain);
                    return ret;
                };
                Application.Run(mainForm);
            }
        }
    }
}