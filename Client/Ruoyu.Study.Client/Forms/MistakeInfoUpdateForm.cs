using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms;

public partial class MistakeInfoUpdateForm : Form
{
    private readonly StuInfoDto _stuInfo;

    private List<StudentSubjectDto> _subjectList;
    private List<GradeItemDto> _gradeList;

    /// <summary>
    /// 获取（可能已被修改的）原始 MistakeDto 对象。
    /// 无论用户是否进行了更改并提交成功，此属性都返回原始对象的实例。
    /// 如果更新成功，该实例的属性已被修改。
    /// </summary>
    public MistakeDto Mistake { get; }

    public MistakeInfoUpdateForm(StuInfoDto stuInfo, MistakeDto mistake)
    {
        _stuInfo = stuInfo ?? throw new ArgumentNullException(nameof(stuInfo));
        Mistake = mistake ?? throw new ArgumentNullException(nameof(mistake));

        InitializeComponent();
        LoadData();
    }

    private void LoadData()
    {
        // 1. 加载学科列表
        _subjectList = StudentApi.GetSubjects(_stuInfo.Id); // 使用传入的学生ID

        if (_subjectList == null || _subjectList.Count == 0)
        {
            MessageBox.Show(@"无法加载该学生的学科信息，请稍后重试。", @"数据加载失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            this.DialogResult = DialogResult.Abort;
            this.Close();
            return;
        }

        // 2. 绑定学科 (使用匿名类型避免硬编码 DisplayMember/ValueMember)
        var subjectBindingList = new List<object>();
        foreach (var subject in _subjectList)
        {
            subjectBindingList.Add(new { DisplayName = subject.Name, Value = subject.Id });
        }
        comboSubject.DataSource = subjectBindingList;
        comboSubject.DisplayMember = "DisplayName"; // 绑定到匿名类型的属性
        comboSubject.ValueMember = "Value";

        // 3. 加载年级列表
        _gradeList = GradeApi.GetAll();

        if (_gradeList == null || _gradeList.Count == 0)
        {
            MessageBox.Show(@"无法加载年级信息，请稍后重试。", @"数据加载失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            this.DialogResult = DialogResult.Abort;
            this.Close();
            return;
        }

        // 4. 绑定年级 (同样使用匿名类型)
        var gradeBindingList = new List<object>();
        foreach (var grade in _gradeList)
        {
            gradeBindingList.Add(new { DisplayName = grade.Name, Value = grade.Id });
        }
        comboGrade.DataSource = gradeBindingList;
        comboGrade.DisplayMember = "DisplayName";
        comboGrade.ValueMember = "Value";

        // 5. 恢复选中状态
        // 注意：SelectedValue 需要与 ValueMember 对应的类型匹配
        comboSubject.SelectedValue = Mistake.SubjectId;
        comboGrade.SelectedValue = Mistake.Grade;

        // 6. 恢复备注
        txtComments.Text = Mistake.Comments ?? string.Empty;

        // 7. 默认选中第一项（理论上 SelectedValue 已处理，但作为兜底）
        if (comboSubject.SelectedIndex == -1 && comboSubject.Items.Count > 0) comboSubject.SelectedIndex = 0;
        if (comboGrade.SelectedIndex == -1 && comboGrade.Items.Count > 0) comboGrade.SelectedIndex = 0;
    }

    private void OnOkClick(object sender, EventArgs e)
    {
        // 1. 禁用按钮，防止重复点击
        btnOK.Enabled = false;
        btnCancel.Enabled = false;

        // 2. 显示等待光标
        this.Cursor = Cursors.WaitCursor;

        try
        {
            // 3. 记录原始值，用于判断是否有更改
            var originalSubjectId = Mistake.SubjectId;
            var originalGradeId = Mistake.Grade;
            var originalComments = Mistake.Comments ?? string.Empty;

            // 4. 直接修改 _originalMistake 对象的属性
            if (comboSubject.SelectedValue != null)
            {
                var newSubjectId = (int)comboSubject.SelectedValue;
                if (newSubjectId != originalSubjectId)
                {
                    Mistake.SubjectId = newSubjectId;
                }
            }

            if (comboGrade.SelectedValue != null)
            {
                var newGradeId = (int)comboGrade.SelectedValue;
                if (newGradeId != originalGradeId)
                {
                    Mistake.Grade = newGradeId;
                }
            }

            var newComments = txtComments.Text.Trim();
            if (newComments != originalComments)
            {
                Mistake.Comments = string.IsNullOrEmpty(newComments) ? null : newComments;
            }

            var updatedMistake = new MistakeDto { Id = Mistake.Id };
            // 5. 检查是否有实际更改
            var hasChanges = false;
            if(Mistake.SubjectId != originalSubjectId)
            {
                updatedMistake.SubjectId = Mistake.SubjectId;
                hasChanges = true;
            }
            if(Mistake.Grade != originalGradeId)
            {
                updatedMistake.Grade = Mistake.Grade;
                hasChanges = true;
            }
            if ((Mistake.Comments ?? string.Empty) != originalComments)
            {
                updatedMistake.Comments = Mistake.Comments ?? string.Empty;
                hasChanges = true;
            }

            // 6. 如果没有更改，则直接关闭
            if (!hasChanges)
            {
                this.DialogResult = DialogResult.Cancel; // 操作完成，无更改
                this.Close();
                return;
            }

            // 7. 调用 API 更新 (提交修改后的 _originalMistake 对象)
            var isSuccess = MistakeApi.Update(_stuInfo.Id, updatedMistake);

            if (isSuccess)
            {
                // 更新成功
                MessageBox.Show(@"错题信息更新成功。", @"成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.DialogResult = DialogResult.OK; // 表示操作成功且对象已更新
                this.Close();
            }
            else
            {
                // API 返回 false (例如，后端验证失败)
                // （可选）回滚本地更改？通常不建议，因为用户可能想保留更改再试。
                // 这里选择保留用户输入，让他们决定是否重试。
                MessageBox.Show(@"更新失败，请检查网络或稍后重试。", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                // 重新启用按钮，允许用户重试
                btnOK.Enabled = true;
                btnCancel.Enabled = true;
                this.Cursor = Cursors.Default;
            }
        }
        catch (Exception ex)
        {
            // 捕获未处理的异常（如网络问题、API 抛出的异常等）
            MessageBox.Show(@$"更新过程中发生错误: {ex.Message}", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            // 重新启用按钮，允许用户重试
            btnOK.Enabled = true;
            btnCancel.Enabled = true;
            this.Cursor = Cursors.Default;
        }
    }
}