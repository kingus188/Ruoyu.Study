using Qz.Infra.Auth.WinForms.Base;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client;

public class ControlProvider : IControlProvider
{
    public IEnumerable<KeyValuePair<string, Control>> GetControls(string role)
    {
        var ucl = new UclMain(role);
        ucl.Init();
        var controls = new List<KeyValuePair<string, Control>>
        {
            new(string.Empty, ucl)
        };
        return controls;
    }
}