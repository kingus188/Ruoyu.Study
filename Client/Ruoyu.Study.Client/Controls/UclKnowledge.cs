using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Client.Base.Api;
using Ruoyu.Study.Client.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls
{ 
    public partial class UclKnowledge : UserControl
    {
        private int _currentPage = 1;
        private int _pageSize = 20; // 注意：后端 All 方法要求 pageSize >= 10
        private int _totalPages = 0;
        private string _searchName = "";
        private string _searchGrade = ""; // 存储搜索的年级ID字符串
        private string _searchSubject = ""; // 存储搜索的学科ID字符串

        private List<GradeItemDto> _allGrades = new List<GradeItemDto>();
        private List<SubjectDto> _allSubjects = new List<SubjectDto>();

        public UclKnowledge()
        {
            InitializeComponent();
            InitializeCustomComponents(); // 初始化自定义组件
            RefreshData(); // 初始化加载数据
        }

        private void InitializeCustomComponents()
        {
            // 初始化年级下拉框
            LoadGradeComboBox();

            // 初始化学科下拉框
            LoadSubjectComboBox();

            // 设置 DataGridView 的 CellFormatting 事件处理器
            knowledgeDataGridView.CellFormatting += KnowledgeDataGridView_CellFormatting;
        }

        private void LoadGradeComboBox()
        {
            try
            {
                _allGrades = GradeApi.GetAll(); // 从 API 获取所有年级
                if (_allGrades != null)
                {
                    // 添加一个 "全部" 选项
                    var allGradeItem = new GradeItemDto { Id = 0, Name = "全部" };
                    var gradeItemsWithAll = new List<GradeItemDto> { allGradeItem };
                    gradeItemsWithAll.AddRange(_allGrades);

                    cmbGrade.DisplayMember = "Name"; // 显示年级名称
                    cmbGrade.ValueMember = "Id";     // 使用年级ID作为值
                    cmbGrade.DataSource = gradeItemsWithAll;
                    cmbGrade.SelectedIndex = 0; // 默认选择 "全部"
                }
                else
                {
                    // 处理获取年级列表失败的情况
                    MessageBox.Show("获取年级列表失败。", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    cmbGrade.DataSource = new List<GradeItemDto> { new GradeItemDto { Id = 0, Name = "加载失败" } };
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载年级数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                cmbGrade.DataSource = new List<GradeItemDto> { new GradeItemDto { Id = 0, Name = "加载错误" } };
            }
        }

        private void LoadSubjectComboBox()
        {
            try
            {
                _allSubjects = SubjectApi.GetMySubjects(); // 从 API 获取我的学科
                if (_allSubjects != null)
                {
                    // 添加一个 "全部" 选项
                    var allSubjectItem = new SubjectDto { Id = 0, Name = "全部" };
                    var subjectItemsWithAll = new List<SubjectDto> { allSubjectItem };
                    subjectItemsWithAll.AddRange(_allSubjects);

                    cmbSubject.DisplayMember = "Name"; // 显示学科名称
                    cmbSubject.ValueMember = "Id";     // 使用学科ID作为值
                    cmbSubject.DataSource = subjectItemsWithAll;
                    cmbSubject.SelectedIndex = 0; // 默认选择 "全部"
                }
                else
                {
                    // 处理获取学科列表失败的情况
                    MessageBox.Show("获取学科列表失败。", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    cmbSubject.DataSource = new List<SubjectDto> { new SubjectDto { Id = 0, Name = "加载失败" } };
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载学科数据时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                cmbSubject.DataSource = new List<SubjectDto> { new SubjectDto { Id = 0, Name = "加载错误" } };
            }
        }

        private void RefreshData()
        {
            try
            {
                PageResultDto<KnowledgeDto> result = null;

                // 根据是否有查询条件选择调用哪个 API
                if (!string.IsNullOrEmpty(_searchName) || !string.IsNullOrEmpty(_searchGrade) || !string.IsNullOrEmpty(_searchSubject))
                {
                    // 调用带过滤条件的 API
                    result = Knowledge.GetByGradeAndSubject(
                        string.IsNullOrEmpty(_searchGrade) ? null : _searchGrade,
                        string.IsNullOrEmpty(_searchSubject) ? null : _searchSubject,
                        _currentPage,
                        _pageSize
                    );
                }
                else
                {
                    // 调用查询所有知识点的 API
                    result = Knowledge.All(_currentPage, _pageSize);
                }

                if (result != null)
                {
                    // 绑定数据到 DataGridView
                    knowledgeDataGridView.DataSource = result.Items.ToList();

                    // 更新分页信息
                    _totalPages = result.TotalPage;
                    lblPageInfo.Text = $"第 {_currentPage} 页，共 {_totalPages} 页 (总计 {result.TotalCount} 条)";
                }
                else
                {
                    // 处理 API 返回 null 的情况
                    knowledgeDataGridView.DataSource = new List<KnowledgeDto>();
                    lblPageInfo.Text = "第 1 页，共 0 页 (总计 0 条)";
                    _totalPages = 0;
                    _currentPage = 1;
                }
            }
            catch (Exception ex)
            {
                // 捕获并显示所有异常
                MessageBox.Show($"加载知识点数据时出错:\n{ex.Message}\n{ex.InnerException?.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                // 重置数据源和分页信息
                knowledgeDataGridView.DataSource = new List<KnowledgeDto>();
                lblPageInfo.Text = "第 1 页，共 0 页 (总计 0 条)";
                _totalPages = 0;
                _currentPage = 1;
            }
            finally
            {
                UpdateEditDeleteButtonState();
            }
        }


        private void KnowledgeDataGridView_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            // 检查是否是 GradeId 列
            if (knowledgeDataGridView.Columns[e.ColumnIndex].Name == "GradeId" && e.Value != null)
            {
                if (int.TryParse(e.Value.ToString(), out int gradeId))
                {
                    // 使用 GradeApi 获取名称
                    // 注意：GradeApi.GetGradeName 返回空字符串如果找不到或失败
                    // 可以根据需要决定是显示ID还是提示信息
                    string gradeName = GradeApi.GetGradeName(gradeId);
                    if (!string.IsNullOrEmpty(gradeName))
                    {
                        e.Value = gradeName;
                        e.FormattingApplied = true; // 表示我们已经处理了格式化
                    }
                    // 如果 gradeName 为空，可以选择保留原始ID或显示 "未知"
                    // else
                    // {
                    //     e.Value = "未知年级";
                    //     e.FormattingApplied = true;
                    // }
                }
            }
            // 检查是否是 SubjectId 列
            else if (knowledgeDataGridView.Columns[e.ColumnIndex].Name == "SubjectId" && e.Value != null)
            {
                if (int.TryParse(e.Value.ToString(), out int subjectId))
                {
                    // 使用 SubjectApi 获取名称
                    string subjectName = SubjectApi.GetSubjectName(subjectId);
                    if (!string.IsNullOrEmpty(subjectName))
                    {
                        e.Value = subjectName;
                        e.FormattingApplied = true;
                    }
                    // else
                    // {
                    //     e.Value = "未知学科";
                    //     e.FormattingApplied = true;
                    // }
                }
            }
        }


        private void btnSearch_Click(object sender, EventArgs e)
        {
            // 从文本框和下拉框获取搜索条件
            _searchName = txtSearchName.Text.Trim();
            // 从下拉框获取选中的年级ID
            if (cmbGrade.SelectedValue != null && cmbGrade.SelectedValue is int gradeId && gradeId > 0)
            {
                _searchGrade = gradeId.ToString(); // 转换为字符串用于API调用
            }
            else
            {
                _searchGrade = ""; // 如果是 "全部" 或无效，则清空搜索条件
            }

            // 从下拉框获取选中的学科ID
            if (cmbSubject.SelectedValue != null && cmbSubject.SelectedValue is int subjectId && subjectId > 0)
            {
                _searchSubject = subjectId.ToString(); // 转换为字符串用于API调用
            }
            else
            {
                _searchSubject = ""; // 如果是 "全部" 或无效，则清空搜索条件
            }

            _currentPage = 1; // 搜索时重置到第一页
            RefreshData(); // 执行搜索并刷新数据
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            // 清空搜索条件
            txtSearchName.Text = "";
            cmbGrade.SelectedIndex = 0; // 选择 "全部"
            cmbSubject.SelectedIndex = 0; // 选择 "全部"
            _searchName = "";
            _searchGrade = "";
            _searchSubject = "";

            _currentPage = 1; // 刷新时重置到第一页
            RefreshData(); // 刷新数据
        }

        private void btnFirstPage_Click(object sender, EventArgs e)
        {
            if (_currentPage > 1)
            {
                _currentPage = 1;
                RefreshData();
            }
        }

        private void btnPrevPage_Click(object sender, EventArgs e)
        {
            if (_currentPage > 1)
            {
                _currentPage--;
                RefreshData();
            }
        }

        private void btnNextPage_Click(object sender, EventArgs e)
        {
            if (_currentPage < _totalPages)
            {
                _currentPage++;
                RefreshData();
            }
        }

        private void btnLastPage_Click(object sender, EventArgs e)
        {
            if (_totalPages > 0 && _currentPage < _totalPages)
            {
                _currentPage = _totalPages;
                RefreshData();
            }
        }

        private void UpdateEditDeleteButtonState()
        {
            // 获取选中的行
            DataGridViewRow selectedRow = knowledgeDataGridView.CurrentRow;

            // 检查是否选中了行以及选中行的数据源是否有效
            bool isRowSelected = selectedRow != null &&
                                 selectedRow.DataBoundItem is KnowledgeDto selectedKnowledge;

            // 启用或禁用编辑和删除按钮
            btnEdit.Enabled = isRowSelected;
            btnDelete.Enabled = isRowSelected;
        }

        private void knowledgeDataGridView_SelectionChanged(object sender, EventArgs e)
        {
            UpdateEditDeleteButtonState();
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            // 实现添加逻辑，例如打开一个添加知识点的窗体
            MessageBox.Show("添加功能待实现", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnEdit_Click(object sender, EventArgs e)
        {
            // 获取选中的行
            DataGridViewRow selectedRow = knowledgeDataGridView.CurrentRow;

            if (selectedRow != null && selectedRow.DataBoundItem is KnowledgeDto selectedKnowledge)
            {
                // 实现编辑逻辑，例如打开一个编辑知识点的窗体，并传入选中的知识点对象
                MessageBox.Show($"编辑知识点: {selectedKnowledge.Name} (ID: {selectedKnowledge.Id})", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                // FrmEditKnowledge editForm = new FrmEditKnowledge(selectedKnowledge);
                // if (editForm.ShowDialog() == DialogResult.OK)
                // {
                //     // 如果编辑成功，刷新数据
                //     RefreshData();
                // }
            }
            else
            {
                MessageBox.Show("请选择要编辑的知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            // 获取选中的行
            DataGridViewRow selectedRow = knowledgeDataGridView.CurrentRow;

            if (selectedRow != null && selectedRow.DataBoundItem is KnowledgeDto selectedKnowledge)
            {
                // 确认删除
                DialogResult dr = MessageBox.Show($"确定要删除知识点 '{selectedKnowledge.Name}' 吗？", "确认删除", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                if (dr == DialogResult.OK)
                {
                    try
                    {
                        // 调用 API 删除知识点
                        var deleteResult = Knowledge.Delete(selectedKnowledge.Id);
                        if (deleteResult.Success)
                        {
                            MessageBox.Show("知识点删除成功。", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            // 删除成功后刷新数据
                            RefreshData();
                        }
                        else
                        {
                            MessageBox.Show($"删除失败: {deleteResult.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"删除知识点时出错: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请选择要删除的知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

    }
}