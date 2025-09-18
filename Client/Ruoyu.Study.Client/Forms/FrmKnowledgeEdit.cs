using Ruoyu.App.Study.Dto;
using Ruoyu.App.Dto;
using Ruoyu.Client.Base.Api;
using Ruoyu.App.Study.WebApi.Client;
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
        
        // 缓存知识点搜索结果
        private List<KnowledgeDto> _searchResults = new List<KnowledgeDto>();
        private string _selectedParentId = "";

        // 构造函数，根据传入的 dto 决定是编辑还是添加
        public FrmKnowledgeEdit(KnowledgeDto dtoToEdit)
        {
            InitializeComponent();
            
            // 初始化下拉框数据
            InitializeComboBoxes();
            
            // 初始化父节点搜索功能
            InitializeParentKnowledgeSearch();

            if (dtoToEdit != null)
            {
                // 编辑模式
                this.Text = "编辑知识点";
                // 将传入的 dto 数据填充到控件中
                _selectedParentId = dtoToEdit.ParentId ?? "";
                txtName.Text = dtoToEdit.Name ?? "";
                txtDescription.Text = dtoToEdit.Description ?? "";
                
                // 设置年级和科目选择
                SetGradeSelection(dtoToEdit.Grade);
                SetSubjectSelection(dtoToEdit.Subject);
                
                // 设置父节点选择
                SetParentKnowledgeSelection(dtoToEdit.ParentId);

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
        /// 初始化父节点搜索功能
        /// </summary>
        private void InitializeParentKnowledgeSearch()
        {
            // 设置ComboBox的显示和值成员
            cmbParentKnowledge.DisplayMember = "Name";
            cmbParentKnowledge.ValueMember = "Id";
            
            // 初始状态显示搜索框
            txtParentSearch.Visible = true;
            btnSearchParent.Visible = true;
            cmbParentKnowledge.Visible = false;
            
            // 绑定事件
            cmbParentKnowledge.SelectedIndexChanged += CmbParentKnowledge_SelectedIndexChanged;
        }

        /// <summary>
        /// 查询父节点按钮点击事件
        /// </summary>
        private void btnSearchParent_Click(object sender, EventArgs e)
        {
            var searchText = txtParentSearch.Text.Trim();
            
            if (string.IsNullOrEmpty(searchText))
            {
                MessageBox.Show("请输入搜索关键词", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtParentSearch.Focus();
                return;
            }
            
            try
            {
                // 调用API搜索知识点
                var results = Knowledge.Search(searchText);
                if (results != null && results.Count > 0)
                {
                    _searchResults.Clear();
                    // 添加空选项
                    var emptyOption = new KnowledgeDto { Id = "", Name = "无父节点（根节点）" };
                    _searchResults.Add(emptyOption);
                    // 添加搜索结果
                    _searchResults.AddRange(results);
                    // 添加重新搜索选项
                    var researchOption = new KnowledgeDto { Id = "RESEARCH", Name = "重新搜索..." };
                    _searchResults.Add(researchOption);
                    
                    // 绑定数据到ComboBox
                    cmbParentKnowledge.DataSource = null;
                    cmbParentKnowledge.DisplayMember = "Name";
                    cmbParentKnowledge.ValueMember = "Id";
                    cmbParentKnowledge.DataSource = _searchResults;
                    
                    // 切换到选择模式
                    txtParentSearch.Visible = false;
                    btnSearchParent.Visible = false;
                    cmbParentKnowledge.Visible = true;
                    cmbParentKnowledge.Focus();
                }
                else
                {
                    MessageBox.Show("未找到匹配的知识点", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"搜索知识点时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 父节点选择变化事件
        /// </summary>
        private void CmbParentKnowledge_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbParentKnowledge.SelectedItem is KnowledgeDto selectedKnowledge)
            {
                _selectedParentId = selectedKnowledge.Id ?? "";
                
                // 如果选择了"重新搜索"选项，切换回搜索模式
                if (selectedKnowledge.Id == "RESEARCH")
                {
                    txtParentSearch.Text = "";
                    txtParentSearch.Visible = true;
                    btnSearchParent.Visible = true;
                    cmbParentKnowledge.Visible = false;
                    txtParentSearch.Focus();
                }
            }
        }

        /// <summary>
        /// 设置父节点选择
        /// </summary>
        private void SetParentKnowledgeSelection(string parentId)
        {
            if (string.IsNullOrEmpty(parentId))
            {
                // 显示搜索框，不选择任何父节点
                txtParentSearch.Text = "";
                txtParentSearch.Visible = true;
                btnSearchParent.Visible = true;
                cmbParentKnowledge.Visible = false;
                return;
            }
            
            try
            {
                // 根据ID获取知识点信息
                var knowledge = Knowledge.Get(parentId);
                if (knowledge != null)
                {
                    // 准备搜索结果
                    _searchResults.Clear();
                    var emptyOption = new KnowledgeDto { Id = "", Name = "无父节点（根节点）" };
                    _searchResults.Add(emptyOption);
                    _searchResults.Add(knowledge);
                    var researchOption = new KnowledgeDto { Id = "RESEARCH", Name = "重新搜索..." };
                    _searchResults.Add(researchOption);
                    
                    // 绑定数据并选择
                    cmbParentKnowledge.DataSource = null;
                    cmbParentKnowledge.DisplayMember = "Name";
                    cmbParentKnowledge.ValueMember = "Id";
                    cmbParentKnowledge.DataSource = _searchResults;
                    cmbParentKnowledge.SelectedItem = knowledge;
                    
                    // 切换到选择模式
                    txtParentSearch.Visible = false;
                    btnSearchParent.Visible = false;
                    cmbParentKnowledge.Visible = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"获取父节点信息时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                // 显示搜索框
                txtParentSearch.Text = "";
                txtParentSearch.Visible = true;
                btnSearchParent.Visible = true;
                cmbParentKnowledge.Visible = false;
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
            KnowledgeData.ParentId = _selectedParentId;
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