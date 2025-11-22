using System.Collections.Generic;
using System.Windows.Forms;
using Ruoyu.Study.Vocabulary.Contract.Protos;

namespace Ruoyu.Study.Vocabulary.Test.Controls
{
    public partial class VocabularyBookListTableControl : UserControl
    {
        // 当前选中的单词本
        private VocabularyBookDto? _selectedBook;
        
        // 当前页码和页大小
        private int _currentPage = 1;
        private int _pageSize = 10;
        private int _totalCount = 0;
        
        // 构造函数
        public VocabularyBookListTableControl()
        {
            InitializeComponent();
            InitializeDataGridView();
            ConfigureResponsiveLayout();
        }
        
        // 配置响应式布局
        private void ConfigureResponsiveLayout()
        {
            this.Dock = DockStyle.Fill;
            
            // 创建一个TableLayoutPanel来布局DataGridView和分页控件
            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
            tableLayoutPanel.Dock = DockStyle.Fill;
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // DataGridView行
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));  // 分页控件行，增加高度
            tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            
            // 将现有的DataGridView添加到TableLayoutPanel
            dgvBooks.Dock = DockStyle.Fill;
            tableLayoutPanel.Controls.Add(dgvBooks, 0, 0);
            
            // 创建分页信息标签
            Label lblPagination = new Label();
            lblPagination.Dock = DockStyle.Fill;
            lblPagination.TextAlign = ContentAlignment.MiddleCenter;
            lblPagination.BackColor = System.Drawing.Color.LightGray;
            lblPagination.BorderStyle = BorderStyle.FixedSingle;
            lblPagination.Font = new System.Drawing.Font("Microsoft Sans Serif", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            lblPagination.Name = "lblPagination";
            lblPagination.Text = "暂无数据"; // 设置默认文本
            tableLayoutPanel.Controls.Add(lblPagination, 0, 1);
            
            // 清除当前控件并添加TableLayoutPanel
            this.Controls.Clear();
            this.Controls.Add(tableLayoutPanel);
            
            // 初始化分页信息
            UpdatePaginationInfo();
        }
        
        // 获取和设置当前页码
        public int CurrentPage
        {
            get { return _currentPage; }
            set { _currentPage = value; UpdatePaginationInfo(); }
        }
        
        // 获取和设置页大小
        public int PageSize
        {
            get { return _pageSize; }
            set { _pageSize = value; UpdatePaginationInfo(); }
        }
        
        // 获取和设置总记录数
        public int TotalCount
        {
            get { return _totalCount; }
            set { _totalCount = value; UpdatePaginationInfo(); }
        }
        
        // 更新分页信息显示
        private void UpdatePaginationInfo()
        {
            Label? lblPagination = this.Controls.Find("lblPagination", true).FirstOrDefault() as Label;
            if (lblPagination != null)
            {
                if (_totalCount == 0)
                {
                    lblPagination.Text = "暂无数据";
                }
                else
                {
                    int totalPages = (_totalCount + _pageSize - 1) / _pageSize;
                    lblPagination.Text = $"第 {_currentPage} 页，共 {totalPages} 页，总记录数：{_totalCount}，每页 {_pageSize} 条";
                }
            }
        }

        private void InitializeDataGridView()
        {
            // 设置DataGridView属性
            dgvBooks.AutoGenerateColumns = false;
            dgvBooks.AllowUserToAddRows = false;
            dgvBooks.ReadOnly = true;
            dgvBooks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvBooks.MultiSelect = false;
            dgvBooks.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvBooks.Dock = DockStyle.Fill;
            
            // 添加列
            DataGridViewTextBoxColumn idColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Id",
                HeaderText = "ID",
                Name = "Id",
                FillWeight = 20,
                Width = 80
            };
            dgvBooks.Columns.Add(idColumn);
            
            DataGridViewTextBoxColumn nameColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = "BookName",
                HeaderText = "名称",
                Name = "Name",
                FillWeight = 30
            };
            dgvBooks.Columns.Add(nameColumn);
            
            DataGridViewTextBoxColumn descriptionColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Description",
                HeaderText = "描述",
                Name = "Description",
                FillWeight = 50
            };
            dgvBooks.Columns.Add(descriptionColumn);
            
            // 添加选择变更事件处理
            dgvBooks.SelectionChanged += dgvBooks_SelectionChanged;
            
            // 添加SizeChanged事件以支持响应式布局
            dgvBooks.SizeChanged += OnDataGridViewSizeChanged;
        }
        
        // DataGridView大小改变事件处理
        private void OnDataGridViewSizeChanged(object? sender, EventArgs e)
        {
            // 确保列宽适应变化
            if (dgvBooks.Columns.Count > 0)
            {
                // 固定ID列宽度，让名称和描述列自适应
                dgvBooks.Columns["Name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                dgvBooks.Columns["Description"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                dgvBooks.AutoResizeColumns();
            }
        }

        // 设置单词本列表数据（支持分页）
        public void SetBooks(IEnumerable<VocabularyBookDto> books, int totalCount, int currentPage, int pageSize)
        {
            // 保存分页信息
            _totalCount = totalCount;
            _currentPage = currentPage;
            _pageSize = pageSize;
            
            // 清除之前的选择
            _selectedBook = null;
            
            // 将数据绑定到DataGridView
            dgvBooks.DataSource = books != null ? new List<VocabularyBookDto>(books) : null;
            
            // 确保选择模式正确
            dgvBooks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvBooks.MultiSelect = false;
            
            // 更新分页信息显示
            UpdatePaginationInfo();
        }
        
        // 重载版本 - 兼容原有调用
        public void SetBooks(IEnumerable<VocabularyBookDto> books)
        {
            int count = books?.Count() ?? 0;
            SetBooks(books, count, 1, count);
        }
        
        // 保留原有方法以兼容
        public void SetDataSource(IEnumerable<VocabularyBookDto> books)
        {
            SetBooks(books);
        }

        public void ClearDataSource()
        {
            dgvBooks.DataSource = null;
            _totalCount = 0;
            _currentPage = 1;
            UpdatePaginationInfo();
        }

        // 选中行改变事件
        public event EventHandler SelectionChanged;

        // 内部处理DataGridView的SelectionChanged事件
        private void dgvBooks_SelectionChanged(object sender, EventArgs e)
        {
            // 更新当前选中的单词本
            if (dgvBooks.SelectedRows.Count > 0)
            {
                _selectedBook = dgvBooks.SelectedRows[0].DataBoundItem as VocabularyBookDto;
            }
            else
            {
                _selectedBook = null;
            }
            
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        // 获取选中的单词本
        public VocabularyBookDto GetSelectedBook()
        {
            if (dgvBooks.SelectedRows.Count > 0)
            {
                return dgvBooks.SelectedRows[0].DataBoundItem as VocabularyBookDto;
            }
            return null;
        }
    }
}