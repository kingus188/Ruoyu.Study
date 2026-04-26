using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Ruoyu.Study.Student.Admin.Desktop.Services;
using Ruoyu.Study.Student.Database.Entities;

namespace Ruoyu.Study.Student.Admin.Desktop.Forms;

internal class AddStudentForm : Form
{
    private readonly AdminStudentService _service;
    private readonly StudentProfileEntity? _existingEntity;
    private readonly List<string> _existingUserIds;
    private readonly bool _isEditMode;

    private readonly TextBox _nameTextBox;
    private readonly ComboBox _gradeComboBox;
    private readonly Panel _userIdsPanel;
    private readonly List<TextBox> _userIdTextBoxes = new();
    private readonly Button _saveButton;

    public AddStudentForm(AdminStudentService service, StudentProfileEntity? existingEntity = null, List<string>? existingUserIds = null)
    {
        _service = service;
        _existingEntity = existingEntity;
        _existingUserIds = existingUserIds ?? new List<string>();
        _isEditMode = existingEntity != null;

        Text = _isEditMode ? "Edit Student" : "Add Student";
        Size = new Size(500, 450);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var mainPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20)
        };

        var nameLabel = new Label { Text = "Student Name:", Location = new Point(20, 20), AutoSize = true };
        _nameTextBox = new TextBox
        {
            Location = new Point(140, 17),
            Size = new Size(300, 25),
            MaxLength = 100
        };

        var gradeLabel = new Label { Text = "Grade:", Location = new Point(20, 60), AutoSize = true };
        _gradeComboBox = new ComboBox
        {
            Location = new Point(140, 57),
            Size = new Size(300, 25),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        for (int i = 1; i <= 12; i++)
            _gradeComboBox.Items.Add($"Grade {i}");
        _gradeComboBox.SelectedIndex = 0;

        var userIdsLabel = new Label
        {
            Text = "Associated Users (* at least one):",
            Location = new Point(20, 100),
            AutoSize = true
        };

        _userIdsPanel = new Panel
        {
            Location = new Point(20, 125),
            Size = new Size(420, 200),
            AutoScroll = true,
            BorderStyle = BorderStyle.FixedSingle
        };

        var addUserBtn = new Button
        {
            Text = "+ Add",
            Location = new Point(20, 335),
            Size = new Size(80, 30)
        };
        addUserBtn.Click += BtnAddUser_Click;

        var removeUserBtn = new Button
        {
            Text = "- Remove",
            Location = new Point(110, 335),
            Size = new Size(80, 30)
        };
        removeUserBtn.Click += BtnRemoveUser_Click;

        _saveButton = new Button
        {
            Text = "Save",
            Location = new Point(280, 335),
            Size = new Size(80, 30)
        };
        _saveButton.Click += BtnSave_Click;

        var cancelButton = new Button
        {
            Text = "Cancel",
            Location = new Point(370, 335),
            Size = new Size(80, 30)
        };
        cancelButton.Click += (s, e) => DialogResult = DialogResult.Cancel;

        mainPanel.Controls.AddRange(new Control[] { nameLabel, _nameTextBox, gradeLabel, _gradeComboBox, userIdsLabel, _userIdsPanel, addUserBtn, removeUserBtn, _saveButton, cancelButton });

        Controls.Add(mainPanel);

        if (_isEditMode)
        {
            _nameTextBox.Text = _existingEntity!.Name;
            _gradeComboBox.SelectedIndex = Math.Clamp(_existingEntity.Grade - 1, 0, 11);
            foreach (var uid in _existingUserIds)
                AddUserIdRow(uid);
        }
        else
        {
            AddUserIdRow();
        }

        _nameTextBox.TextChanged += ValidateForm;
    }

    private void AddUserIdRow(string value = "")
    {
        var y = _userIdTextBoxes.Count * 32;
        var textBox = new TextBox
        {
            Location = new Point(5, y + 5),
            Size = new Size(390, 25),
            MaxLength = 36,
            Text = value
        };
        _userIdsPanel.Controls.Add(textBox);
        _userIdTextBoxes.Add(textBox);
    }

    private void BtnAddUser_Click(object? sender, EventArgs e) => AddUserIdRow();

    private void BtnRemoveUser_Click(object? sender, EventArgs e)
    {
        if (_userIdTextBoxes.Count <= 1)
        {
            MessageBox.Show("At least one user ID is required.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var last = _userIdTextBoxes[^1];
        _userIdsPanel.Controls.Remove(last);
        _userIdTextBoxes.RemoveAt(_userIdTextBoxes.Count - 1);
        last.Dispose();
    }

    private void ValidateForm(object? sender, EventArgs e)
    {
        _saveButton.Enabled = !string.IsNullOrWhiteSpace(_nameTextBox.Text);
    }

    private async void BtnSave_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_nameTextBox.Text))
        {
            MessageBox.Show("Student name is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var userIds = _userIdTextBoxes
            .Select(tb => tb.Text.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();

        if (userIds.Count == 0)
        {
            MessageBox.Show("At least one user ID is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            if (_isEditMode)
            {
                var success = await _service.UpdateStudentAsync(
                    _existingEntity!.Id,
                    _nameTextBox.Text.Trim(),
                    _gradeComboBox.SelectedIndex + 1,
                    userIds).ConfigureAwait(true);

                if (success)
                {
                    MessageBox.Show("Student updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                }
                else
                {
                    MessageBox.Show("Failed to update student.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                await _service.CreateStudentAsync(
                    _nameTextBox.Text.Trim(),
                    _gradeComboBox.SelectedIndex + 1,
                    userIds).ConfigureAwait(true);

                MessageBox.Show("Student created successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Operation failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
