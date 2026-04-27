using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Ruoyu.Study.Student.Admin.Desktop.Services;

namespace Ruoyu.Study.Student.Admin.Desktop.Forms;

internal class UserMappingForm : Form
{
    private readonly AdminStudentService _service;
    private readonly Guid? _initialStudentId;

    private readonly RadioButton _byStudentRadio;
    private readonly RadioButton _byUserRadio;
    private readonly TextBox _searchTextBox;
    private readonly Button _searchButton;
    private readonly Label _infoLabel;
    private readonly ListBox _mappingListBox;
    private readonly Button _addButton;
    private readonly Button _removeButton;

    public UserMappingForm(AdminStudentService service, Guid? initialStudentId = null)
    {
        _service = service;
        _initialStudentId = initialStudentId;

        Text = "Student-User Relationship Management";
        Size = new Size(550, 500);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(450, 400);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var modePanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 35,
            Padding = new Padding(10, 5, 10, 5)
        };

        _byStudentRadio = new RadioButton { Text = "Search by Student", Location = new Point(10, 8), Checked = true, AutoSize = true };
        _byUserRadio = new RadioButton { Text = "Search by User", Location = new Point(180, 8), AutoSize = true };
        _byStudentRadio.CheckedChanged += Mode_Changed;
        modePanel.Controls.AddRange(new Control[] { _byStudentRadio, _byUserRadio });

        var searchPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 45,
            Padding = new Padding(10, 5, 10, 5)
        };

        var searchLabel = new Label { Text = "ID:", Location = new Point(10, 12), AutoSize = true };
        _searchTextBox = new TextBox { Location = new Point(35, 9), Size = new Size(340, 25) };
        _searchTextBox.KeyPress += (s, e) =>
        {
            if (e.KeyChar == '\r') { e.Handled = true; _ = SearchAsync(); }
        };

        _searchButton = new Button { Text = "Search", Location = new Point(385, 7), Size = new Size(80, 28) };
        _searchButton.Click += (s, e) => _ = SearchAsync();

        searchPanel.Controls.AddRange(new Control[] { searchLabel, _searchTextBox, _searchButton });

        _infoLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 25,
            Padding = new Padding(10, 5, 10, 0),
            ForeColor = Color.Gray
        };

        var listPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 0, 10, 5)
        };

        _mappingListBox = new ListBox
        {
            Dock = DockStyle.Fill,
            SelectionMode = SelectionMode.MultiExtended
        };

        var actionPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            Padding = new Padding(10, 5, 10, 5)
        };

        _addButton = new Button { Text = "+ Add User", Location = new Point(10, 5), Size = new Size(100, 28) };
        _addButton.Click += BtnAdd_Click;

        _removeButton = new Button { Text = "- Remove Selected", Location = new Point(120, 5), Size = new Size(130, 28) };
        _removeButton.Click += BtnRemove_Click;

        var closeButton = new Button { Text = "Close", Location = new Point(430, 5), Size = new Size(80, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        closeButton.Click += (s, e) => Close();

        actionPanel.Controls.AddRange(new Control[] { _addButton, _removeButton, closeButton });
        listPanel.Controls.Add(_mappingListBox);

        Controls.Add(listPanel);
        Controls.Add(actionPanel);
        Controls.Add(_infoLabel);
        Controls.Add(searchPanel);
        Controls.Add(modePanel);

        if (_initialStudentId.HasValue)
        {
            _searchTextBox.Text = _initialStudentId.Value.ToString();
            Load += (s, e) => _ = SearchAsync();
        }
    }

    private void Mode_Changed(object? sender, EventArgs e)
    {
        _infoLabel.Text = "";
        _mappingListBox.Items.Clear();
        _addButton.Text = _byStudentRadio.Checked ? "+ Add User" : "+ Add Student";
        _removeButton.Text = _byStudentRadio.Checked ? "- Remove Selected" : "- Remove Selected";
    }

    private Guid? CurrentStudentId { get; set; }
    private string? CurrentUserId { get; set; }

    private async Task SearchAsync()
    {
        var searchText = _searchTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(searchText))
        {
            MessageBox.Show("Please enter an ID to search.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _mappingListBox.Items.Clear();

            if (_byStudentRadio.Checked)
            {
                if (!Guid.TryParse(searchText, out var studentId))
                {
                    MessageBox.Show("Invalid Student ID format (GUID expected).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                CurrentStudentId = studentId;
                CurrentUserId = null;

                var entity = await _service.GetStudentByIdAsync(studentId).ConfigureAwait(true);
                if (entity == null)
                {
                    MessageBox.Show("Student not found.", "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _infoLabel.Text = "";
                    return;
                }

                _infoLabel.Text = $"Student: {entity.Name} (Grade {entity.Grade})";

                var userIds = await _service.GetUserIdsByStudentIdAsync(studentId).ConfigureAwait(true);
                foreach (var uid in userIds)
                    _mappingListBox.Items.Add(uid);
            }
            else
            {
                CurrentUserId = searchText;
                CurrentStudentId = null;

                _infoLabel.Text = $"User: {searchText}";

                var students = await _service.GetStudentsByUserIdAsync(searchText).ConfigureAwait(true);
                foreach (var s in students)
                    _mappingListBox.Items.Add($"{s.Id}  -  {s.Name} (Grade {s.Grade})");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Search failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void BtnAdd_Click(object? sender, EventArgs e)
    {
        if (_byStudentRadio.Checked && CurrentStudentId == null)
        {
            MessageBox.Show("Please search for a student first.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_byUserRadio.Checked && CurrentUserId == null)
        {
            MessageBox.Show("Please search for a user first.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var input = PromptDialog.Show(
            _byStudentRadio.Checked ? "Enter User ID to add:" : "Enter Student ID to add:",
            "Add Mapping",
            maxLength: 36);

        if (string.IsNullOrWhiteSpace(input)) return;

        try
        {
            if (_byStudentRadio.Checked)
            {
                var success = await _service.LinkUserAsync(CurrentStudentId!.Value, input.Trim()).ConfigureAwait(true);
                if (success)
                    await SearchAsync();
                else
                    MessageBox.Show("Failed to add user mapping.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                if (!Guid.TryParse(input.Trim(), out var studentId))
                {
                    MessageBox.Show("Invalid Student ID format (GUID expected).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var success = await _service.LinkUserAsync(studentId, CurrentUserId!).ConfigureAwait(true);
                if (success)
                    await SearchAsync();
                else
                    MessageBox.Show("Failed to add student mapping.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to add mapping: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void BtnRemove_Click(object? sender, EventArgs e)
    {
        if (_mappingListBox.SelectedItems.Count == 0)
        {
            MessageBox.Show("Please select items to remove.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_byStudentRadio.Checked && CurrentStudentId != null)
        {
            var selectedUserIds = _mappingListBox.SelectedItems.Cast<string>().ToList();

            var remainingCount = _mappingListBox.Items.Count - selectedUserIds.Count;
            if (remainingCount < 1)
            {
                MessageBox.Show("Cannot remove the last user association. A student must have at least one user.",
                    "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Are you sure you want to remove {selectedUserIds.Count} user association(s)?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            try
            {
                foreach (var userId in selectedUserIds)
                {
                    await _service.UnlinkUserAsync(CurrentStudentId.Value, userId).ConfigureAwait(true);
                }
                await SearchAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to remove mapping: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        else if (_byUserRadio.Checked && CurrentUserId != null)
        {
            var selectedItems = _mappingListBox.SelectedItems.Cast<string>().ToList();
            var confirm = MessageBox.Show(
                $"Are you sure you want to remove {selectedItems.Count} association(s)?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            try
            {
                foreach (var item in selectedItems)
                {
                    var parts = item.Split("  -  ", StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length > 0 && Guid.TryParse(parts[0].Trim(), out var studentId))
                    {
                        await _service.UnlinkUserAsync(studentId, CurrentUserId).ConfigureAwait(true);
                    }
                }
                await SearchAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to remove mapping: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

internal static class PromptDialog
{
    public static string? Show(string prompt, string title, int maxLength = 0)
    {
        using var form = new Form
        {
            Text = title,
            Size = new Size(400, 160),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var label = new Label { Text = prompt, Location = new Point(15, 15), AutoSize = true };
        var textBox = new TextBox { Location = new Point(15, 45), Size = new Size(350, 25) };
        if (maxLength > 0) textBox.MaxLength = maxLength;

        var okBtn = new Button { Text = "OK", Location = new Point(200, 80), Size = new Size(80, 28), DialogResult = DialogResult.OK };
        var cancelBtn = new Button { Text = "Cancel", Location = new Point(285, 80), Size = new Size(80, 28), DialogResult = DialogResult.Cancel };

        form.Controls.AddRange(new Control[] { label, textBox, okBtn, cancelBtn });
        form.AcceptButton = okBtn;
        form.CancelButton = cancelBtn;

        return form.ShowDialog() == DialogResult.OK ? textBox.Text.Trim() : null;
    }
}
