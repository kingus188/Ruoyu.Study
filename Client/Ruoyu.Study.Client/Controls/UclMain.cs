using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.Client.Base.Api;

namespace Ruoyu.Study.Client.Controls;

public partial class UclMain : UserControl
{
    private readonly List<UserControl> _controls = [];
    private readonly int _subject = 1;
    private LoginStatus _loginStatus;

    public UclMain()
    {
        InitializeComponent();
        tabControl.Controls.Clear();
    }

    public void Init(LoginStatus loginStatus)
    {
        _loginStatus = loginStatus;

        if(_loginStatus.Role == "Teacher")
        {
            AddTablePage("错题", new UclTeacherMistake());
        }

        var stu = WebApiClient.Instance.GetMyStudents();
        if (stu is { Count: > 0 })
        {
            foreach (var st in stu)
            {
                this.cbx_MyStudent.Items.Add(st);
            }
        }

        if(cbx_MyStudent.Items.Count > 0)
        {
            cbx_MyStudent.SelectedIndex = 0;
            SetStudent();
        }
    }

    private void btn_SetStu_Click(object sender, EventArgs e)
    {
        SetStudent();
    }

    private void SetStudent()
    {
        var stu = cbx_MyStudent.SelectedItem as StuInfoDto;
        if(stu == null)
        {
            MessageBox.Show("请先选择学生");
            return;
        }

        foreach(var control in _controls)
        {
            if(control is IRuoyuTable table)
            {
                table.Init(_loginStatus, stu, _subject);
            }
        }
    }

    private void AddTablePage(string pageName, UserControl contentCtl)
    {
        _controls.Add(contentCtl);

        var page = new TabPage();
        tabControl.Controls.Add(page);

        page.Name = pageName;
        page.Padding = new Padding(3);
        page.Text = pageName;
        page.UseVisualStyleBackColor = true;

        page.Controls.Add(contentCtl);
        contentCtl.Dock = DockStyle.Fill;
    }
}