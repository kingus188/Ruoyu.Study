using System;
using System.Windows.Forms;
using AdminTool.Services;

namespace AdminTool.Forms;

public class MainForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;
    private Panel _contentPanel = null!;
    private Label _lblStatus = null!;

    public MainForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        InitializeComponent();
        UpdateStatusBar();
    }

    private void InitializeComponent()
    {
        Text = "QuantumZhou Identity 管理工具";
        Size = new System.Drawing.Size(900, 650);
        StartPosition = FormStartPosition.CenterScreen;

        var menuStrip = new MenuStrip();

        var menuFile = new ToolStripMenuItem("文件(&F)");
        var menuExit = new ToolStripMenuItem("退出(&X)", null, (s, e) => Close());
        menuFile.DropDownItems.Add(menuExit);

        var menuManagement = new ToolStripMenuItem("管理(&M)");
        var menuUsers = new ToolStripMenuItem("用户管理(&U)", null, (s, e) => ShowForm(new UserManagementForm(_grpcClient)));
        var menuApps = new ToolStripMenuItem("应用注册(&A)", null, (s, e) => ShowForm(new AppRegistrationForm(_grpcClient)));
        menuManagement.DropDownItems.Add(menuUsers);
        menuManagement.DropDownItems.Add(menuApps);

        var menuHelp = new ToolStripMenuItem("帮助(&H)");
        var menuAbout = new ToolStripMenuItem("关于(&A)", null, (s, e) => MessageBox.Show("QuantumZhou Identity 管理工具 v1.0", "关于", MessageBoxButtons.OK, MessageBoxIcon.Information));
        menuHelp.DropDownItems.Add(menuAbout);

        menuStrip.Items.Add(menuFile);
        menuStrip.Items.Add(menuManagement);
        menuStrip.Items.Add(menuHelp);

        MainMenuStrip = menuStrip;
        Controls.Add(menuStrip);

        var sidePanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 180,
            BackColor = System.Drawing.Color.FromArgb(240, 240, 240),
            Padding = new Padding(10)
        };

        var lblNav = new Label
        {
            Text = "功能导航",
            Font = new System.Drawing.Font("Microsoft YaHei", 12, System.Drawing.FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 30
        };
        sidePanel.Controls.Add(lblNav);

        var btnUsers = new Button
        {
            Text = "用户管理",
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 10, 0, 5),
            FlatStyle = FlatStyle.Flat,
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White
        };
        btnUsers.Click += (s, e) => ShowForm(new UserManagementForm(_grpcClient));
        sidePanel.Controls.Add(btnUsers);
        btnUsers.BringToFront();

        var btnApps = new Button
        {
            Text = "应用注册",
            Dock = DockStyle.Top,
            Height = 40,
            Margin = new Padding(0, 5, 0, 5),
            FlatStyle = FlatStyle.Flat,
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White
        };
        btnApps.Click += (s, e) => ShowForm(new AppRegistrationForm(_grpcClient));
        sidePanel.Controls.Add(btnApps);
        btnApps.BringToFront();

        Controls.Add(sidePanel);

        _contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(10)
        };
        Controls.Add(_contentPanel);

        var statusStrip = new StatusStrip();
        _lblStatus = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            ForeColor = System.Drawing.Color.Green,
            AutoSize = true
        };
        statusStrip.Items.Add(new ToolStripControlHost(_lblStatus));
        Controls.Add(statusStrip);

        ShowForm(new UserManagementForm(_grpcClient));
    }

    private void ShowForm(Form form)
    {
        _contentPanel.Controls.Clear();
        form.TopLevel = false;
        form.FormBorderStyle = FormBorderStyle.None;
        form.Dock = DockStyle.Fill;
        _contentPanel.Controls.Add(form);
        form.Show();
    }

    private void UpdateStatusBar()
    {
        _lblStatus.Text = $"已连接: {_grpcClient.ServerAddress} | AppId: {_grpcClient.AppId}";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grpcClient?.Dispose();
        base.OnFormClosing(e);
    }
}
