using Ruoyu.App.Study.Dto;
using Ruoyu.App.Dto;
using Ruoyu.Client.Base.Api;
using Qz.Infra.Auth.WebApi.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Forms
{
    public partial class FrmKnowledgeEdit : Form
    {
        // 用于存储窗体间传递的数据
        public AddKnowledgeDto KnowledgeData { get; private set; }
        
        // 缓存年级和科目数据
        private List<GradeItemDto> _allGrades;
        private List<SubjectDto> _allSubjects;

        // 构造函数，根据传入的 dto 决定是编辑还是添加
        public FrmKnowledgeEdit(KnowledgeDto dtoToEdit)
        {
            InitializeComponent();
            
            // 初始化下拉框数据
            InitializeComboBoxes();

            if (dtoToEdit != null)
            {
                // 编辑模式
                this.Text = "编辑知识点";
                // 将传入的 dto 数据填充到控件中
                txtParentId.Text = dtoToEdit.ParentId;
                txtName.Text = dtoToEdit.Name ?? "";
                txtDescription.Text = dtoToEdit.Description ?? "";
                
                // 设置年级和科目选择
                SetGradeSelection(dtoToEdit.Grade);
                SetSubjectSelection(dtoToEdit.Subject);

                // 创建一个副本用于编辑，避免直接修改原始数据
                KnowledgeData = new AddKnowledgeDto
                {
                    ParentId = dtoToEdit.ParentId,
                    Name = dtoToEdit.Name,
                    Description = dtoToEdit.Description,
                    Grade = dtoToEdit.Grade,
                    Subject = dtoToEdit.Subject
                };
            }
            else
            {
                // 添加模式
                this.Text = "添加知识点";
                // 初始化为空或默认值
                KnowledgeData = new AddKnowledgeDto();
            }
        }

        /// <summary>
        /// 初始化年级和科目下拉框
        /// </summary>
        private void InitializeComboBoxes()
        {
            try
            {
                // 加载年级数据
                LoadGradeComboBox();
                
                // 加载科目数据
                LoadSubjectComboBox();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"初始化数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 加载年级下拉框
        /// </summary>
        private void LoadGradeComboBox()
        {
            try
            {
                _allGrades = GradeApi.GetAll();
                if (_allGrades != null && _allGrades.Count > 0)
                {
                    // 添加空选项
                    var gradeItems = new List<object> { new { Id = 0, Name = "请选择年级" } };
                    gradeItems.AddRange(_allGrades.Select(g => new { g.Id, g.Name }));

                    cmbGrade.DataSource = gradeItems;
                    cmbGrade.DisplayMember = "Name";
                    cmbGrade.ValueMember = "Id";
                    cmbGrade.SelectedIndex = 0; // 默认选择空选项
                }
                else
                {
                    MessageBox.Show("获取年级列表失败。", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    cmbGrade.DataSource = new List<object> { new { Id = 0, Name = "加载失败" } };
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载年级数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                cmbGrade.DataSource = new List<object> { new { Id = 0, Name = "加载错误" } };
            }
        }

        /// <summary>
        /// 加载科目下拉框
        /// </summary>
        private void LoadSubjectComboBox()
        {
            try
            {
                // 使用用户API获取科目（暂时使用GetMySubjects，后续可以改为管理员API）
                _allSubjects = SubjectApi.GetMySubjects();
                if (_allSubjects != null && _allSubjects.Count > 0)
                {
                    // 添加空选项
                    var subjectItems = new List<object> { new { Id = 0, Name = "请选择科目" } };
                    subjectItems.AddRange(_allSubjects.Select(s => new { s.Id, s.Name }));

                    cmbSubject.DataSource = subjectItems;
                    cmbSubject.DisplayMember = "Name";
                    cmbSubject.ValueMember = "Id";
                    cmbSubject.SelectedIndex = 0; // 默认选择空选项
                }
                else
                {
                    MessageBox.Show("获取科目列表失败。", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    cmbSubject.DataSource = new List<object> { new { Id = 0, Name = "加载失败" } };
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载科目数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                cmbSubject.DataSource = new List<object> { new { Id = 0, Name = "加载错误" } };
            }
        }

        /// <summary>
        /// 设置年级选择
        /// </summary>
        private void SetGradeSelection(int? gradeId)
        {
            if (gradeId.HasValue && gradeId.Value > 0)
            {
                cmbGrade.SelectedValue = gradeId.Value;
            }
            else
            {
                cmbGrade.SelectedIndex = 0; // 选择空选项
            }
        }

        /// <summary>
        /// 设置科目选择
        /// </summary>
        private void SetSubjectSelection(int? subjectId)
        {
            if (subjectId.HasValue && subjectId.Value > 0)
            {
                cmbSubject.SelectedValue = subjectId.Value;
            }
            else
            {
                cmbSubject.SelectedIndex = 0; // 选择空选项
            }
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            // 验证输入
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("知识点名称不能为空。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtName.Focus();
                return;
            }

            // 验证年级选择
            if (cmbGrade.SelectedValue == null || !(cmbGrade.SelectedValue is int gradeId) || gradeId <= 0)
            {
                MessageBox.Show("请选择有效的年级。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbGrade.Focus();
                return;
            }

            // 验证科目选择
            if (cmbSubject.SelectedValue == null || !(cmbSubject.SelectedValue is int subjectId) || subjectId <= 0)
            {
                MessageBox.Show("请选择有效的科目。", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbSubject.Focus();
                return;
            }

            // 获取年级和科目选择
            int? grade = null;
            int? subject = null;
            
            if (cmbGrade.SelectedValue != null && cmbGrade.SelectedValue is int gradeIdValue && gradeIdValue > 0)
            {
                grade = gradeIdValue;
            }
            
            if (cmbSubject.SelectedValue != null && cmbSubject.SelectedValue is int subjectIdValue && subjectIdValue > 0)
            {
                subject = subjectIdValue;
            }

            // 更新 KnowledgeData 对象
            KnowledgeData.ParentId = txtParentId.Text.Trim();
            KnowledgeData.Name = txtName.Text.Trim();
            KnowledgeData.Description = txtDescription.Text.Trim();
            KnowledgeData.Grade = grade;
            KnowledgeData.Subject = subject;

            // 设置 DialogResult 为 OK，表示操作成功
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            // 设置 DialogResult 为 Cancel，表示取消操作
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }
    }
}