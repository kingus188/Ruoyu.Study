using Qz.Infra.Auth.WinForms.Base;
using Ruoyu.Study.Client;
using System.Collections.Generic;
using System.Windows.Forms;

public class ControlProvider : IControlProvider
{
    public IEnumerable<KeyValuePair<string, Control>> GetControls(string role)
    {
        var ucl = new UclMain(role);
        ucl.Init();
        var controls = new List<KeyValuePair<string, Control>>
        {
            new(role, ucl)
        };
        return controls;
    }
}
