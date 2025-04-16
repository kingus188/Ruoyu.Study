using Qz.Infra.Auth.WinForms.Base;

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
            loginForm.Text = @"µÇÂ¼";
#if DEBUG
            loginForm.SetServerAddress("https://test.jz.quantumzhou.com/api");
            loginForm.SetServerAddress("http://localhost:8001");
            loginForm.Init("Test", "qwe123");
#else
            loginForm.SetServerAddress("https://jz.quantumzhou.com/api", false);
#endif
            loginForm.SwitchLoginMethod = false;
            loginForm.ApiVersion = "1.0.0";

            if (loginForm.ShowDialog() != DialogResult.OK) 
            { 
                return; 
            }

            var mainForm = new MainForm();
            mainForm.DisableTokenMenu();
#if !DEBUG
            mainForm.WindowState = FormWindowState.Maximized;
#endif
            mainForm.SetTitle("JZ");
            mainForm.FuncGetTabControls = role =>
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
}