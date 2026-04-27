using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Ruoyu.Study.Student.Admin.Desktop.Services;

namespace Ruoyu.Study.Student.Admin.Desktop.Forms;

internal class StudentListForm : Form
{
    private readonly AdminStudentService _service;
    private readonly DataGridView _dataGridView;
    private readonly TextBox _searchTextBox;
    private readonly ComboBox _gradeComboBox;
    private readonly Button _searchButton;
    private readonly Button _addButton;
    private readonly Button _prevButton;
    private readonly Button _nextButton;
    private readonly Label _pageInfoLabel;
    private readonly ContextMenuStrip _contextMenu;

    private int _currentPage = 1;
    private int _totalCount;
    private const int PageSize = 20;

    public StudentListForm(AdminStudentService service)
    {
        _service = service;

        Text = "Student List";
        Size = new Size(900, 600);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(700, 400);

        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
            Padding = new Padding(5)
        };

        var searchLabel = new Label { Text = "Search:", Location = new Point(5, 15), AutoSize = true };
        _searchTextBox = new TextBox { Location = new Point(60, 12), Size = new Size(180, 25) };
        _searchTextBox.KeyPress += (s, e) =>
        {
            if (e.KeyChar == '\r') { e.Handled = true; SearchAndRefresh(); }
        };

        var gradeLabel = new Label { Text = "Grade:", Location = new Point(260, 15), AutoSize = true };
        _gradeComboBox = new ComboBox
        {
            Location = new Point(310, 12),
            Size = new Size(80, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _gradeComboBox.Items.Add("All");
        for (int i = 1; i <= 12; i++)
            _gradeComboBox.Items.Add($"Grade {i}");
        _gradeComboBox.SelectedIndex = 0;

        _searchButton = new Button { Text = "Search", Location = new Point(400, 10), Size = new Size(75, 30) };
        _searchButton.Click += (s, e) => SearchAndRefresh();

        _addButton = new Button { Text = "+ Add Student", Location = new Point(740, 10), Size = new Size(120, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        _addButton.Click += BtnAdd_Click;

        topPanel.Controls.AddRange(new Control[] { searchLabel, _searchTextBox, gradeLabel, _gradeComboBox, _searchButton, _addButton });

        _dataGridView = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None
        };

        _dataGridView.Columns.Add("colId", "ID");
        _dataGridView.Columns.Add("colName", "Name");
        _dataGridView.Columns.Add("colGrade", "Grade");
        _dataGridView.Columns.Add("colUserCount", "User Count");
        _dataGridView.Columns.Add("colCreatedAt", "Created At");

        _dataGridView.Columns["colId"]!.FillWeight = 30;
        _dataGridView.Columns["colName"]!.FillWeight = 25;
        _dataGridView.Columns["colGrade"]!.FillWeight = 15;
        _dataGridView.Columns["colUserCount"]!.FillWeight = 15;
        _dataGridView.Columns["colCreatedAt"]!.FillWeight = 15;

        _dataGridView.CellDoubleClick += DataGridView_CellDoubleClick;

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.Add("Edit", null, ContextEdit_Click);
        _contextMenu.Items.Add("Delete", null, ContextDelete_Click);
        _contextMenu.Items.Add("-");
        _contextMenu.Items.Add("Manage User Mappings", null, ContextMappings_Click);
        _dataGridView.ContextMenuStrip = _contextMenu;
        _contextMenu.Opening += (s, e) =>
        {
            var hasRow = _dataGridView.SelectedRows.Count > 0;
            _contextMenu.Items[0]!.Enabled = hasRow;
            _contextMenu.Items[1]!.Enabled = hasRow;
            _contextMenu.Items[3]!.Enabled = hasRow;
        };

        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            Padding = new Padding(5)
        };

        _prevButton = new Button { Text = "< Prev", Location = new Point(5, 5), Size = new Size(80, 28), Enabled = false };
        _prevButton.Click += BtnPrev_Click;

        _pageInfoLabel = new Label { Location = new Point(100, 10), AutoSize = true, Text = "Page 0 / 0" };

        _nextButton = new Button { Text = "Next >", Location = new Point(250, 5), Size = new Size(80, 28), Enabled = false };
        _nextButton.Click += BtnNext_Click;

        bottomPanel.Controls.AddRange(new Control[] { _prevButton, _pageInfoLabel, _nextButton });

        Controls.Add(_dataGridView);
        Controls.Add(topPanel);
        Controls.Add(bottomPanel);

        Load += async (s, e) => await LoadDataAsync();
    }

    private string? GetNameFilter() => string.IsNullOrWhiteSpace(_searchTextBox.Text) ? null : _searchTextBox.Text.Trim();

    private int? GetGradeFilter()
    {
        if (_gradeComboBox.SelectedIndex <= 0) return null;
        return _gradeComboBox.SelectedIndex;
    }

    private void SearchAndRefresh()
    {
        _currentPage = 1;
        _ = LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        try
        {
            var nameFilter = GetNameFilter();
            var gradeFilter = GetGradeFilter();

            _totalCount = await _service.GetStudentCountAsync(nameFilter, gradeFilter).ConfigureAwait(true);
            var students = await _service.GetStudentsAsync(nameFilter, gradeFilter, _currentPage, PageSize).ConfigureAwait(true);

            _dataGridView.Rows.Clear();
            foreach (var s in students)
            {
                _dataGridView.Rows.Add(
                    s.Id.ToString(),
                    s.Name,
                    $"Grade {s.Grade}",
                    s.UserCount.ToString(),
                    s.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                );
            }

            var totalPages = Math.Max(1, (int)Math.Ceiling((double)_totalCount / PageSize));
            _pageInfoLabel.Text = $"Page {_currentPage} / {totalPages}    Total: {_totalCount} records";
            _prevButton.Enabled = _currentPage > 1;
            _nextButton.Enabled = _currentPage < totalPages;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to load data: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Guid? GetSelectedStudentId()
    {
        if (_dataGridView.SelectedRows.Count == 0) return null;
        var value = _dataGridView.SelectedRows[0]!.Cells["colId"]!.Value?.ToString();
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private string? GetSelectedStudentName()
    {
        if (_dataGridView.SelectedRows.Count == 0) return null;
        return _dataGridView.SelectedRows[0]!.Cells["colName"]!.Value?.ToString();
    }

    private async void DataGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        await OpenEditFormAsync();
    }

    private async void ContextEdit_Click(object? sender, EventArgs e) => await OpenEditFormAsync();

    private async Task OpenEditFormAsync()
    {
        var id = GetSelectedStudentId();
        if (id == null) return;

        var profile = await _service.GetStudentByIdAsync(id.Value).ConfigureAwait(true);
        if (profile == null) return;

        var userIds = await _service.GetUserIdsByStudentIdAsync(id.Value).ConfigureAwait(true);

        using var form = new AddStudentForm(_service, profile, userIds);
        if (form.ShowDialog(this) == DialogResult.OK)
            await LoadDataAsync();
    }

    private async void ContextDelete_Click(object? sender, EventArgs e)
    {
        var id = GetSelectedStudentId();
        var name = GetSelectedStudentName();
        if (id == null) return;

        var result = MessageBox.Show(
            $"Are you sure you want to delete student \"{name}\"? This action cannot be undone.",
            "Confirm Delete",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (result != DialogResult.Yes) return;

        try
        {
            var success = await _service.DeleteStudentAsync(id.Value).ConfigureAwait(true);
            if (success)
            {
                MessageBox.Show("Student deleted successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadDataAsync();
            }
            else
            {
                MessageBox.Show("Failed to delete student.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to delete: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ContextMappings_Click(object? sender, EventArgs e)
    {
        var id = GetSelectedStudentId();
        if (id == null) return;

        using var form = new UserMappingForm(_service, id.Value);
        form.ShowDialog(this);
    }

    private async void BtnAdd_Click(object? sender, EventArgs e)
    {
        using var form = new AddStudentForm(_service);
        if (form.ShowDialog(this) == DialogResult.OK)
            await LoadDataAsync();
    }

    private async void BtnPrev_Click(object? sender, EventArgs e)
    {
        if (_currentPage > 1)
        {
            _currentPage--;
            await LoadDataAsync();
        }
    }

    private async void BtnNext_Click(object? sender, EventArgs e)
    {
        var totalPages = (int)Math.Ceiling((double)_totalCount / PageSize);
        if (_currentPage < totalPages)
        {
            _currentPage++;
            await LoadDataAsync();
        }
    }
}
