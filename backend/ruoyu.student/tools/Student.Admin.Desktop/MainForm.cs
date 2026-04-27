using System;
using System.Drawing;
using System.Windows.Forms;
using Ruoyu.Study.Student.Admin.Desktop.Forms;
using Ruoyu.Study.Student.Admin.Desktop.Services;

namespace Ruoyu.Study.Student.Admin.Desktop;

internal class MainForm : Form
{
    private readonly AdminStudentService _service;
    private readonly StatusStrip _statusStrip;
    private readonly ToolStripStatusLabel _connectionStatus;

    public MainForm(AdminStudentService service)
    {
        _service = service;

        Text = "Student Learning Management System";
        Size = new Size(600, 400);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var menuStrip = new MenuStrip
        {
            Items =
            {
                new ToolStripMenuItem("File", null, (s, e) => Application.Exit()),
                new ToolStripMenuItem("Help", null, (s, e) => MessageBox.Show(
                    "Student Learning Management System v1.0\n\ngRPC admin client for student management.",
                    "About", MessageBoxButtons.OK, MessageBoxIcon.Information))
            }
        };

        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20)
        };

        var titleLabel = new Label
        {
            Text = "Student Learning Management System",
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(20, 20)
        };

        var btnStudentManagement = new Button
        {
            Text = "Student Management\r\nOpen student list",
            Size = new Size(240, 80),
            Location = new Point(40, 80),
            Font = new Font("Segoe UI", 11)
        };
        btnStudentManagement.Click += BtnStudentManagement_Click;

        var btnRelationManagement = new Button
        {
            Text = "Relation Management\r\nManage student-user links",
            Size = new Size(240, 80),
            Location = new Point(300, 80),
            Font = new Font("Segoe UI", 11)
        };
        btnRelationManagement.Click += BtnRelationManagement_Click;

        panel.Controls.Add(titleLabel);
        panel.Controls.Add(btnStudentManagement);
        panel.Controls.Add(btnRelationManagement);

        _connectionStatus = new ToolStripStatusLabel
        {
            Text = "Checking gRPC connection...",
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var userLabel = new ToolStripStatusLabel
        {
            Text = "Current User: Admin",
            BorderSides = ToolStripStatusLabelBorderSides.Left,
            BorderStyle = Border3DStyle.Etched
        };

        _statusStrip = new StatusStrip
        {
            Items = { _connectionStatus, userLabel }
        };

        Controls.Add(panel);
        Controls.Add(menuStrip);
        Controls.Add(_statusStrip);
        MainMenuStrip = menuStrip;

        Load += MainForm_Load;
    }

    private async void MainForm_Load(object? sender, EventArgs e)
    {
        var (success, message) = await _service.TestConnectionAsync().ConfigureAwait(true);
        _connectionStatus.Text = success
            ? $"Status: Connected to {_service.ServerAddress}"
            : $"Status: Connection failed - {message}";
        _connectionStatus.ForeColor = success ? Color.Green : Color.Red;
    }

    private void BtnStudentManagement_Click(object? sender, EventArgs e)
    {
        using var form = new StudentListForm(_service);
        form.ShowDialog(this);
    }

    private void BtnRelationManagement_Click(object? sender, EventArgs e)
    {
        using var form = new UserMappingForm(_service);
        form.ShowDialog(this);
    }
}
