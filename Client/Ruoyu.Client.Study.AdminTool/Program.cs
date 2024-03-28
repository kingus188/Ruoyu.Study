using Qz.Infra.Auth.WinForms.Base;
using Qz.Infra.Auth.WinForms.Manage;
using Ruoyu.Client.Manage;

namespace Ruoyu.Client.Study.AdminTool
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
            loginForm.ApiVersion = "1.0.0";
#else
            loginForm.ApiVersion = "1.0.0";
#endif
            //loginForm.ServerAddress = "https://jz.quantumzhou.com/study/api"; 
            loginForm.ServerAddress = "http://localhost:8001";
            if (loginForm.ShowDialog() == DialogResult.OK)
            {
                Application.Run(new MainForm
                {
                    FuncGetTabControls = GetControls
                });
            }
        }

        private static Dictionary<string, Control> GetControls(string role)
        {
            var ret = new Dictionary<string, Control>();
            if (role == "Administrator")
            {
                ret.Add("AllUser", new UclAdmin());
                ret.Add("Student", new UclRuoyuAdmin());
                ret.Add("Study", new UclStudyAdmin());
            }

            return ret;
        }
    }
}