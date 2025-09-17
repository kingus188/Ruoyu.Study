using Qz.Infra.Auth.WebApi.Client.Dto;
using Ruoyu.App.Study.Dto;
using Ruoyu.App.Study.WebApi.Client;
using Ruoyu.Study.Client.Forms;
using System;
using System.Windows.Forms;

namespace Ruoyu.Study.Client.Controls
{
    public partial class UclKnowledge : UserControl
    {
        private int _currentPage = 1;
        private int _totalPages;
        private int _pageSize = 20; // 默认页面大小
        private string _searchName = "";
        private string _searchGrade = "";
        private string _searchSubject = "";

        // 用于存储当前选中的知识点，以便编辑和删除
        private KnowledgeDto _selectedKnowledge;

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
            btnFirstPage.Click += (_, _) => NavigateToPage(1);
            btnPrevPage.Click += (_, _) => NavigateToPage(_currentPage - 1);
            btnNextPage.Click += (_, _) => NavigateToPage(_currentPage + 1);
            btnLastPage.Click += (_, _) => NavigateToPage(_totalPages);
            btnGoPage.Click += BtnGoPage_Click;

            // 绑定查询按钮事件
            tsbSearch.Click += TsbSearch_Click;
            tsbToggleSearch.Click += TsbToggleSearch_Click;

            // 绑定工具栏按钮事件
            tsbAdd.Click += TsbAdd_Click;
            tsbEdit.Click += TsbEdit_Click;
            // 注意：根据提供的 API 代码，Knowledge.Delete 方法不存在。
            // tsbDelete.Click += TsbDelete_Click; 
            tsbRefresh.Click += TsbRefresh_Click;

            // 绑定 DataGridView 选择变化事件
            dgvKnowledges.SelectionChanged += DgvKnowledges_SelectionChanged;

            // 初始化查询面板为展开状态
            ToggleSearchPanel(true);

            // 初始状态下禁用删除按钮，因为 Delete API 方法缺失
            tsbDelete.Enabled = false;
            // 如果将来添加了 Delete 方法，可以取消上面的行，并取消下面的行的注释
            // tsbDelete.Click += TsbDelete_Click; 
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
            // 注意：由于 Delete API 方法缺失，删除按钮保持禁用状态。
            // tsbDelete.Enabled = _selectedKnowledge != null;
        }


        #region 工具栏事件

        private void TsbRefresh_Click(object sender, EventArgs e)
        {
            RefreshData();
        }

        /*
        // 注意：根据提供的 API 代码，Knowledge.Delete 方法不存在。
        // 此方法被注释掉。
        private async void TsbDelete_Click(object sender, EventArgs e) // 使用 async
        {
            if (_selectedKnowledge == null)
            {
                MessageBox.Show(@"请先选择一个知识点。", @"提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirmResult = MessageBox.Show(@$"确定要删除知识点 '{_selectedKnowledge.Name}' 吗？\n此操作不可逆。",
                @"确认删除",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirmResult == DialogResult.Yes)
            {
                try
                {
                    // 调用 Delete API
                    // var result = await Knowledge.Delete(_selectedKnowledge.Id); // 假设 Delete 是异步的并返回结果
                    // if (result.Code == 0) // 假设 Code 0 表示成功
                    // {
                    //     MessageBox.Show(@"删除成功。", @"成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    //     RefreshData(); // 删除成功后刷新数据
                    // }
                    // else
                    // {
                    //     MessageBox.Show(@$"删除失败: {result.Message}", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    // }

                }
                catch (Exception ex)
                {
                    MessageBox.Show(@$"删除过程中发生错误: {ex.Message}", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
        */

        private void TsbEdit_Click(object sender, EventArgs e)
        {
            if (_selectedKnowledge == null)
            {
                MessageBox.Show(@"请先选择一个知识点。", @"提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // 使用 FrmKnowledgeEdit 窗口进行编辑
            FrmKnowledgeEdit editForm = new FrmKnowledgeEdit(_selectedKnowledge);
            if (editForm.ShowDialog() == DialogResult.OK)
            {
                // 编辑成功后，调用 Update API
                try
                {
                    var updateDto = new KnowledgeDto
                    {
                        Id = _selectedKnowledge.Id, // 确保 ID 被传递
                        ParentId = editForm.KnowledgeData.ParentId,
                        Name = editForm.KnowledgeData.Name,
                        Description = editForm.KnowledgeData.Description,
                        Subject = editForm.KnowledgeData.Subject,
                        Grade = editForm.KnowledgeData.Grade
                    };

                    // 修正：API 返回 bool，true 表示成功
                    bool success = Knowledge.Update(updateDto); // 调用 Update API
                    if (success)
                    {
                        MessageBox.Show(@"更新成功。", @"成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RefreshData(); // 更新成功后刷新
                    }
                    else
                    {
                        // 如果 API 设计是返回 false 表示失败，但不抛异常，这里可能需要调整
                        // 根据提供的 API 代码，失败通常会抛出异常
                        MessageBox.Show(@"更新失败。", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(@$"更新过程中发生错误: {ex.Message}", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void TsbAdd_Click(object sender, EventArgs e)
        {
            // 使用 FrmKnowledgeEdit 窗口进行添加 (传入 null 或新的 AddKnowledgeDto)
            FrmKnowledgeEdit addForm = new FrmKnowledgeEdit(null); // null 表示添加模式
            if (addForm.ShowDialog() == DialogResult.OK)
            {
                // 添加成功后，调用 Add API
                try
                {
                    var addDto = new AddKnowledgeDto
                    {
                        ParentId = addForm.KnowledgeData.ParentId,
                        Name = addForm.KnowledgeData.Name,
                        Description = addForm.KnowledgeData.Description,
                        Subject = addForm.KnowledgeData.Subject,
                        Grade = addForm.KnowledgeData.Grade
                    };
                    // 修正：API 返回 bool，true 表示成功
                    bool success = Knowledge.Add(addDto); // 调用 Add API
                    if (success)
                    {
                        MessageBox.Show(@"添加成功。", @"成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        RefreshData(); // 添加成功后刷新
                    }
                    else
                    {
                        // 如果 API 设计是返回 false 表示失败，但不抛异常，这里可能需要调整
                        // 根据提供的 API 代码，失败通常会抛出异常
                        MessageBox.Show(@"添加失败。", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(@$"添加过程中发生错误: {ex.Message}", @"错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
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
                // 使用 Absolute 或 Percent，根据需要调整
                tlpMain.RowStyles[1].Height = 100; // 展开时设置固定高度
                tlpMain.RowStyles[1].SizeType = SizeType.Absolute;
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
                    MessageBox.Show(@$"请输入 1 到 {_totalPages} 之间的页码。", @"无效页码", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                MessageBox.Show(@"请输入有效的数字页码。", @"无效输入", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

                // 修正：API 直接返回 PageResultDto<KnowledgeDto> 或抛出异常
                // 不再检查 Code
                if (result != null) // 如果 API 成功返回（即使 Items 为空）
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
                    // 理论上，如果 API 失败会抛出异常，这里处理 result 为 null 的意外情况
                    bsKnowledges.DataSource = null;
                    dgvKnowledges.DataSource = bsKnowledges;
                    _totalPages = 0;
                    lblPageInfo.Text = @"第 0 页，共 0 页 (共 0 条记录)";
                    lblTotalCount.Text = @"总数: 0";
                    btnFirstPage.Enabled = false;
                    btnPrevPage.Enabled = false;
                    btnNextPage.Enabled = false;
                    btnLastPage.Enabled = false;
                    txtGoPage.Text = "1";
                    MessageBox.Show(@"未能加载数据。", @"数据加载失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                // 修正：捕获 API 调用异常
                MessageBox.Show(@$"加载数据失败: {ex.Message}", @"API 错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                bsKnowledges.DataSource = null;
                dgvKnowledges.DataSource = bsKnowledges;
                // 重置分页信息
                _totalPages = 0;
                lblPageInfo.Text = @"第 0 页，共 0 页 (共 0 条记录)";
                lblTotalCount.Text = @"总数: 0";
                btnFirstPage.Enabled = false;
                btnPrevPage.Enabled = false;
                btnNextPage.Enabled = false;
                btnLastPage.Enabled = false;
                txtGoPage.Text = "1";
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