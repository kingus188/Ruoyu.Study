using Qz.Infra.Auth.WebApi.Client;
using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Service.Dto;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Api;
using Ruoyu.Study.Client.Base;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls;

public partial class UclMain : UserControl
{
    private readonly List<UserControl> _businessControls = [];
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

        switch(_loginStatus.Role)
        {
            case Roles.Teacher:
                AddTablePage("查阅错题", new UclMistake());
                AddTablePage("批改作业", new UclTask());
                break;
            case Roles.Parents:
                AddTablePage("错题管理", new UclMistake());
                AddTablePage("提交作业", new UclTask());
                break;
        }

        var stu = WebApiClient.Instance.GetMyStudents();
        if (stu is { Count: > 0 })
        {
            foreach (var st in stu)
            {
                this.cbx_MyStudent.Items.Add(st);
            }
        }

        if (cbx_MyStudent.Items.Count > 0)
        {
            cbx_MyStudent.SelectedIndex = 0;
        }
    }

    private void cbx_MyStudent_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (cbx_MyStudent.SelectedItem is not StuInfoDto stu)
        {
            return;
        }

        foreach (var control in _businessControls)
        {
            if (control is IBusinessControl table)
            {
                table.Init(_loginStatus, stu, _subject);
            }
        }
    }

    private void AddTablePage(string pageName, UserControl control)
    {
        _businessControls.Add(control);

        var page = new TabPage();
        tabControl.Controls.Add(page);

        page.Name = pageName;
        page.Padding = new Padding();
        page.Text = pageName;
        page.UseVisualStyleBackColor = true;

        page.Controls.Add(control);
        control.Dock = DockStyle.Fill;
    }
}