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
    private int _subject = 1;
    private readonly string _role;
    private List<StudentSubjectDto> _currentStudentSubjects = [];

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
            // 初始化学科选择
            LoadStudentSubjects();
        }
    }

    private void cbx_MyStudent_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (cbx_MyStudent.SelectedItem is not StuInfoDto stu)
        {
            return;
        }

        // 加载学生的学科列表
        LoadStudentSubjects();
        
        // 通知所有业务控件学生已更改
        NotifyBusinessControls();
    }

    private void cbx_Subject_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (cbx_Subject.SelectedItem is StudentSubjectDto selectedSubject)
        {
            _subject = selectedSubject.SubjectId;
        }
        else if (cbx_Subject.SelectedItem is SubjectDto subjectDto)
        {
            _subject = subjectDto.Id;
        }
        else
        {
            _subject = 1; // 默认学科
        }

        // 通知所有业务控件学科已更改
        NotifyBusinessControls();
    }

    /// <summary>
    /// 加载当前学生的学科列表
    /// </summary>
    private void LoadStudentSubjects()
    {
        if (cbx_MyStudent.SelectedItem is not StuInfoDto stu)
        {
            cbx_Subject.DataSource = null;
            cbx_Subject.Items.Clear();
            return;
        }

        try
        {
            // 获取学生的学科列表
            _currentStudentSubjects = StudentApi.GetSubjects(stu.Id);
            
            if (_currentStudentSubjects != null && _currentStudentSubjects.Count > 0)
            {
                // 设置ComboBox的显示和值成员
                cbx_Subject.DisplayMember = "SubjectName";
                cbx_Subject.ValueMember = "SubjectId";
                cbx_Subject.DataSource = _currentStudentSubjects;
                cbx_Subject.SelectedIndex = 0; // 选择第一个学科
            }
            else
            {
                // 如果没有学科，显示默认选项
                var defaultSubjects = new List<SubjectDto> 
                { 
                    new SubjectDto { Id = 1, Name = "默认学科" } 
                };
                cbx_Subject.DisplayMember = "Name";
                cbx_Subject.ValueMember = "Id";
                cbx_Subject.DataSource = defaultSubjects;
                cbx_Subject.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载学生学科信息时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            // 设置默认学科
            var defaultSubjects = new List<SubjectDto> 
            { 
                new SubjectDto { Id = 1, Name = "默认学科" } 
            };
            cbx_Subject.DisplayMember = "Name";
            cbx_Subject.ValueMember = "Id";
            cbx_Subject.DataSource = defaultSubjects;
            cbx_Subject.SelectedIndex = 0;
        }
    }

    /// <summary>
    /// 通知所有业务控件参数已更改
    /// </summary>
    private void NotifyBusinessControls()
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