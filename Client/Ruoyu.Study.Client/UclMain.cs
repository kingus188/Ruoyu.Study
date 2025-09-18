using Ruoyu.App.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Base;
using Ruoyu.Study.Client.Controls;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client;

public partial class UclMain : UserControl
{
    private readonly List<UserControl> _businessControls = [];
    private readonly int _subject = 1;
    private readonly string _role;

    public UclMain(string role = "")
    {
        InitializeComponent();
        tabControl.Controls.Clear();
        _role = role;
    }

    public void Init()
    {
        if(Roles.IsTeacher(_role))
        {
            AddTablePage("查阅错题", new UclMistake());
            AddTablePage("批改作业", new UclTask());
            AddTablePage("题库搜索", new UclQuestion());
        }
        else if(Roles.IsParent(_role))
        {
            AddTablePage("错题管理", new UclMistake());
            AddTablePage("提交作业", new UclTask());
        }
        else if(Roles.IsAssistant(_role))
        {
            AddTablePage("知识点管理", new UclKnowledge());
            AddTablePage("题库管理", new UclQuestion());
        }

        var stu = StudentApi.Get();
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
                table.Init(_role, stu, _subject);
            }
        }
    }

    private void AddTablePage(string pageName, UserControl control)
    {
        _businessControls.Add(control);

        var page = new TabPage();
        tabControl.Controls.Add(page);

        page.Name = pageName;
        page.Padding = new Padding(3);
        page.Text = pageName;
        page.UseVisualStyleBackColor = true;

        page.Controls.Add(control);
        control.Dock = DockStyle.Fill;
    }
}