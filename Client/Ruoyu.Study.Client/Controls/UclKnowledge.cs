using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls
{
    public partial class UclKnowledge : UserControl
    {
        private int _currentPage = 1;
        private int _totalPages = 0;
        private int _pageSize = 20; // 默认页面大小
        private string _searchName = "";
        private string _searchGrade = "";
        private string _searchSubject = "";

        // 用于存储当前选中的知识点，以便编辑和删除
        private KnowledgeDto _selectedKnowledge = null;

        public UclKnowledge()
        {
            InitializeComponent();
            InitializeCustomComponents(); // 初始化自定义组件
            RefreshData(); // 初始化时加载数据
        }

        // 初始化一些设计器中不便设置的属性或事件
        private void InitializeCustomComponents()
        {
            // 设置 DataGridView 样式
            dgvKnowledges.AutoGenerateColumns = false; // 我们手动定义列
            dgvKnowledges.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvKnowledges.MultiSelect = false;
            dgvKnowledges.ReadOnly = true;
            dgvKnowledges.AllowUserToAddRows = false;
            dgvKnowledges.AllowUserToDeleteRows = false;
            dgvKnowledges.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            // 绑定分页按钮事件
            btnFirstPage.Click += (s, e) => NavigateToPage(1);
            btnPrevPage.Click += (s, e) => NavigateToPage(_currentPage - 1);
            btnNextPage.Click += (s, e) => NavigateToPage(_currentPage + 1);
            btnLastPage.Click += (s, e) => NavigateToPage(_totalPages);
            btnGoPage.Click += BtnGoPage_Click;

            // 绑定查询按钮事件
            tsbSearch.Click += TsbSearch_Click;
            tsbToggleSearch.Click += TsbToggleSearch_Click;

            // 绑定工具栏按钮事件
            tsbAdd.Click += TsbAdd_Click;
            tsbEdit.Click += TsbEdit_Click;
            tsbDelete.Click += TsbDelete_Click;
            tsbRefresh.Click += TsbRefresh_Click;

            // 绑定 DataGridView 选择变化事件
            dgvKnowledges.SelectionChanged += DgvKnowledges_SelectionChanged;

            // 初始化查询面板为展开状态
            ToggleSearchPanel(true);
        }

        private void DgvKnowledges_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvKnowledges.CurrentRow != null)
            {
                _selectedKnowledge = dgvKnowledges.CurrentRow.DataBoundItem as KnowledgeDto;
            }
            else
            {
                _selectedKnowledge = null;
            }
            // 更新编辑和删除按钮状态
            UpdateEditDeleteButtonState();
        }

        private void UpdateEditDeleteButtonState()
        {
            tsbEdit.Enabled = _selectedKnowledge != null;
            tsbDelete.Enabled = _selectedKnowledge != null;
        }


        #region 工具栏事件

        private void TsbRefresh_Click(object sender, EventArgs e)
        {
            RefreshData();
        }

        private void TsbDelete_Click(object sender, EventArgs e)
        {
            if (_selectedKnowledge == null)
            {
                MessageBox.Show("请先选择一个知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirmResult = MessageBox.Show($"确定要删除知识点 '{_selectedKnowledge.Name}' 吗？\n此操作不可逆。",
                                     "确认删除",
                                     MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmResult == DialogResult.Yes)
            {
                try
                {
                    // 假设有一个 Delete API，这里用伪代码表示逻辑
                    // var success = Knowledge.Delete(_selectedKnowledge.Id);
                    // if(success) { ... } else { ... }
                    // 由于没有提供 Delete API，我们暂时用模拟
                    MessageBox.Show("删除功能已触发 (需要后端 Delete API 支持)。", "模拟", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    // 删除成功后刷新数据
                    RefreshData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"删除失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void TsbEdit_Click(object sender, EventArgs e)
        {
            if (_selectedKnowledge == null)
            {
                MessageBox.Show("请先选择一个知识点。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // 这里需要一个编辑窗口，例如 FrmKnowledgeEdit
            // FrmKnowledgeEdit editForm = new FrmKnowledgeEdit(_selectedKnowledge);
            // if (editForm.ShowDialog() == DialogResult.OK)
            // {
            //     RefreshData(); // 编辑成功后刷新
            // }
            MessageBox.Show("编辑功能已触发 (需要实现 FrmKnowledgeEdit 窗口)。", "模拟", MessageBoxButtons.OK, MessageBoxIcon.Information);

        }

        private void TsbAdd_Click(object sender, EventArgs e)
        {
            // 这里需要一个添加窗口，例如 FrmKnowledgeAdd
            // FrmKnowledgeAdd addForm = new FrmKnowledgeAdd();
            // if (addForm.ShowDialog() == DialogResult.OK)
            // {
            //     RefreshData(); // 添加成功后刷新
            // }
            MessageBox.Show("添加功能已触发 (需要实现 FrmKnowledgeAdd 窗口)。", "模拟", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        #endregion

        #region 查询事件

        private void TsbToggleSearch_Click(object sender, EventArgs e)
        {
            ToggleSearchPanel(!pnlSearch.Visible);
        }

        private void ToggleSearchPanel(bool show)
        {
            pnlSearch.Visible = show;
            tsbToggleSearch.Text = show ? "收起查询" : "展开查询";
            // 调整 TableLayoutPanel 行高
            if (show)
            {
                tlpMain.RowStyles[1].Height = 100; // 展开时设置固定高度或.AutoSize
                tlpMain.RowStyles[1].SizeType = SizeType.Absolute; // 或.SizeType.AutoSize 如果内容高度可变
            }
            else
            {
                tlpMain.RowStyles[1].Height = 0;
                tlpMain.RowStyles[1].SizeType = SizeType.Absolute;
            }
        }


        private void TsbSearch_Click(object sender, EventArgs e)
        {
            PerformSearch();
        }

        private void PerformSearch()
        {
            _searchName = txtSearchName.Text.Trim();
            _searchGrade = txtSearchGrade.Text.Trim();
            _searchSubject = txtSearchSubject.Text.Trim();
            _currentPage = 1; // 查询时重置到第一页
            RefreshData();
        }

        #endregion

        #region 分页事件

        private void BtnGoPage_Click(object sender, EventArgs e)
        {
            if (int.TryParse(txtGoPage.Text.Trim(), out int pageNumber))
            {
                if (pageNumber >= 1 && pageNumber <= _totalPages)
                {
                    NavigateToPage(pageNumber);
                }
                else
                {
                    MessageBox.Show($"请输入 1 到 {_totalPages} 之间的页码。", "无效页码", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                MessageBox.Show("请输入有效的数字页码。", "无效输入", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void NavigateToPage(int page)
        {
            if (page >= 1 && page <= _totalPages && page != _currentPage)
            {
                _currentPage = page;
                RefreshData();
            }
        }

        #endregion

        /// <summary>
        /// 从 API 获取数据并绑定到 DataGridView
        /// </summary>
        private void RefreshData()
        {
            try
            {
                PageResultDto<KnowledgeDto> result = null;

                // 根据是否有查询条件选择调用哪个 API
                if (!string.IsNullOrEmpty(_searchName) || !string.IsNullOrEmpty(_searchGrade) || !string.IsNullOrEmpty(_searchSubject))
                {
                    // 使用带过滤条件的 API
                    result = Knowledge.GetByGradeAndSubject(
                        string.IsNullOrEmpty(_searchGrade) ? null : _searchGrade,
                        string.IsNullOrEmpty(_searchSubject) ? null : _searchSubject,
                        _currentPage,
                        _pageSize
                    );
                }
                else
                {
                    // 使用获取全部的 API
                    result = Knowledge.All(_currentPage, _pageSize);
                }

                if (result != null)
                {
                    // 绑定数据到 DataGridView
                    bsKnowledges.DataSource = result.Items; // bsKnowledges 是 BindingSource
                    dgvKnowledges.DataSource = bsKnowledges;

                    // 更新分页信息
                    _totalPages = result.TotalPage;
                    lblPageInfo.Text = @$"第 {_currentPage} 页，共 {result.TotalPage} 页 (共 {result.TotalCount} 条记录)";
                    lblTotalCount.Text = @$"总数: {result.TotalCount}";

                    // 更新分页按钮状态
                    btnFirstPage.Enabled = _currentPage > 1;
                    btnPrevPage.Enabled = _currentPage > 1;
                    btnNextPage.Enabled = _currentPage < _totalPages;
                    btnLastPage.Enabled = _currentPage < _totalPages;
                    txtGoPage.Text = _currentPage.ToString();
                }
                else
                {
                    bsKnowledges.DataSource = null;
                    dgvKnowledges.DataSource = bsKnowledges;
                    _totalPages = 0;
                    lblPageInfo.Text = "第 0 页，共 0 页 (共 0 条记录)";
                    lblTotalCount.Text = "总数: 0";
                    btnFirstPage.Enabled = false;
                    btnPrevPage.Enabled = false;
                    btnNextPage.Enabled = false;
                    btnLastPage.Enabled = false;
                    txtGoPage.Text = "1";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载数据失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                bsKnowledges.DataSource = null;
                dgvKnowledges.DataSource = bsKnowledges;
            }
            finally
            {
                UpdateEditDeleteButtonState(); // 刷新后更新按钮状态
            }
        }

        // 如果需要在父窗体或其他地方强制刷新数据
        public void ReloadData()
        {
            _currentPage = 1; // 重置到第一页
            RefreshData();
        }
    }
}