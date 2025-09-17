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
            InitializePaginationUi();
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
            // 绑定完成后隐藏不需要显示的列
            knowledgeDataGridView.DataBindingComplete += KnowledgeDataGridView_DataBindingComplete;
        }

        private void InitializePaginationUi()
        {
            // 设置默认分页大小选项与选中项
            try
            {
                if (cmbPageSize != null)
                {
                    var defaultIndex = 1; // 对应 20
                    if (cmbPageSize.Items.Count == 0)
                    {
                        cmbPageSize.Items.AddRange(new object[] { "10", "20", "50", "100" });
                    }
                    cmbPageSize.SelectedIndex = defaultIndex;
                }
            }
            catch { /* ignore UI init exceptions */ }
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
                // 优先按名称模糊查询（该接口不分页）
                if (!string.IsNullOrWhiteSpace(_searchName))
                {
                    var list = Knowledge.Search(_searchName.Trim()) ?? new List<KnowledgeDto>();
                    knowledgeDataGridView.DataSource = list;
                    _totalPages = 1;
                    _currentPage = 1;
                    lblPageInfo.Text = $"第 1 页，共 1 页 (总计 {list.Count} 条)";
                }
                else
                {
                    PageResultDto<KnowledgeDto> result = null;

                    // 其次按年级/科目过滤（分页接口）
                    if (!string.IsNullOrEmpty(_searchGrade) || !string.IsNullOrEmpty(_searchSubject))
                    {
                        result = Knowledge.GetByGradeAndSubject(
                            string.IsNullOrEmpty(_searchGrade) ? null : _searchGrade,
                            string.IsNullOrEmpty(_searchSubject) ? null : _searchSubject,
                            _currentPage,
                            _pageSize
                        );
                    }
                    else
                    {
                        // 默认分页查询全部
                        result = Knowledge.All(_currentPage, _pageSize);
                    }

                    if (result != null)
                    {
                        knowledgeDataGridView.DataSource = result.Items?.ToList();
                        _totalPages = result.TotalPage;
                        lblPageInfo.Text = $"第 {_currentPage} 页，共 {_totalPages} 页 (总计 {result.TotalCount} 条)";
                    }
                    else
                    {
                        knowledgeDataGridView.DataSource = new List<KnowledgeDto>();
                        lblPageInfo.Text = "第 1 页，共 0 页 (总计 0 条)";
                        _totalPages = 0;
                        _currentPage = 1;
                    }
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

        private void KnowledgeDataGridView_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            // 隐藏不需要展示的列
            if (knowledgeDataGridView.Columns.Contains("Id"))
            {
                knowledgeDataGridView.Columns["Id"].Visible = false;
            }
            if (knowledgeDataGridView.Columns.Contains("ParentId"))
            {
                knowledgeDataGridView.Columns["ParentId"].Visible = false;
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

        private void cmbPageSize_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbPageSize?.SelectedItem is string sizeText && int.TryParse(sizeText, out var size))
            {
                // 后端 All 接口要求 pageSize >= 10
                _pageSize = Math.Max(10, size);
                _currentPage = 1;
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
            var frm = new FrmKnowledgeEdit(null);
            if (frm.ShowDialog() == DialogResult.OK)
            {
                var data = frm.KnowledgeData;
                try
                {
                    var result = Knowledge.Add(data);
                    if (result)
                    {
                        MessageBox.Show("知识点添加成功", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RefreshData();
                    }
                    else
                    {
                        MessageBox.Show("知识点添加失败", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"添加失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void btnEdit_Click(object sender, EventArgs e)
        {
            // 获取选中的行
            DataGridViewRow selectedRow = knowledgeDataGridView.CurrentRow;

            if (selectedRow != null && selectedRow.DataBoundItem is KnowledgeDto selectedKnowledge)
            {
                var frm = new FrmKnowledgeEdit(selectedKnowledge);
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    var updatedData = frm.KnowledgeData;
                    // 更新数据
                    var updateDto = new KnowledgeDto
                    {
                        Id = selectedKnowledge.Id,
                        ParentId = updatedData.ParentId,
                        Name = updatedData.Name,
                        Description = updatedData.Description,
                        Subject = updatedData.Subject,
                        Grade = updatedData.Grade
                    };

                    try
                    {
                        var result = Knowledge.Update(updateDto);
                        if (result)
                        {
                            MessageBox.Show("知识点更新成功", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            RefreshData();
                        }
                        else
                        {
                            MessageBox.Show("知识点更新失败", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"更新失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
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
                    // 注意：当前API没有提供删除方法，需要后端支持
                    MessageBox.Show("删除功能需要后端API支持", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            else
            {
                MessageBox.Show("请选择要删除的知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}