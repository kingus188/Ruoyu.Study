using System;
using System.Drawing;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class MainForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;
    private Panel _contentPanel = null!;
    private Label _lblStatus = null!;
    private Button? _selectedNavButton;
    private Panel? _selectedNavBorder;
    private Form? _currentChildForm;
    private Pen? _sidebarPen;

    public MainForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        _sidebarPen = new Pen(Color.FromArgb(220, 220, 220));
        InitializeComponent();
        UpdateStatusBar();
    }

    private void InitializeComponent()
    {
        Text = "QuantumZhou Identity 管理工具";
        Size = new Size(1100, 760);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Font;
        AutoScaleDimensions = new SizeF(96F, 96F);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.PrimaryDark
        };

        var headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UITheme.PrimaryDark
        };
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16F));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblTitle = new Label
        {
            Text = "QuantumZhou Identity 管理工具",
            Font = new Font(UITheme.BodyFont.FontFamily, UITheme.BodyFont.Size + 2, FontStyle.Regular),
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(20, 0, 0, 0)
        };
        headerLayout.Controls.Add(lblTitle, 0, 0);

        var statusIndicator = UITheme.CreateStatusIndicator(true);
        statusIndicator.Dock = DockStyle.Fill;
        statusIndicator.Margin = new Padding(0, 22, 0, 22);
        headerLayout.Controls.Add(statusIndicator, 1, 0);

        var lblConnection = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            Font = UITheme.BodyFont,
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = true,
            Margin = new Padding(4, 0, 20, 0)
        };
        headerLayout.Controls.Add(lblConnection, 2, 0);

        headerPanel.Controls.Add(headerLayout);
        mainLayout.SetColumnSpan(headerPanel, 2);
        mainLayout.Controls.Add(headerPanel, 0, 0);

        var sidePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.CardBackground,
            Padding = new Padding(0, 16, 0, 0)
        };
        sidePanel.Paint += SidePanel_Paint;

        var sideLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            BackColor = UITheme.CardBackground
        };
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        sideLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblNav = new Label
        {
            Text = "功能导航",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            Margin = new Padding(16, 0, 0, 8)
        };
        sideLayout.Controls.Add(lblNav, 0, 0);

        var btnUsers = CreateNavButton("用户管理");
        btnUsers.Dock = DockStyle.Fill;
        btnUsers.Click += (s, e) =>
        {
            SetSelectedNavButton(btnUsers);
            ShowForm(new UserManagementForm(_grpcClient));
        };
        sideLayout.Controls.Add(btnUsers, 0, 1);

        var btnApps = CreateNavButton("应用注册");
        btnApps.Dock = DockStyle.Fill;
        btnApps.Click += (s, e) =>
        {
            SetSelectedNavButton(btnApps);
            ShowForm(new AppRegistrationForm(_grpcClient));
        };
        sideLayout.Controls.Add(btnApps, 0, 2);

        var btnCallbacks = CreateNavButton("回调管理");
        btnCallbacks.Dock = DockStyle.Fill;
        btnCallbacks.Click += (s, e) =>
        {
            SetSelectedNavButton(btnCallbacks);
            ShowForm(new CallbackManagementForm(_grpcClient));
        };
        sideLayout.Controls.Add(btnCallbacks, 0, 3);

        var btnTokens = CreateNavButton("令牌管理");
        btnTokens.Dock = DockStyle.Fill;
        btnTokens.Click += (s, e) =>
        {
            SetSelectedNavButton(btnTokens);
            ShowForm(new TokenManagementForm(_grpcClient));
        };
        sideLayout.Controls.Add(btnTokens, 0, 4);

        sidePanel.Controls.Add(sideLayout);
        mainLayout.Controls.Add(sidePanel, 0, 1);

        var contentWrapper = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            Padding = new Padding(20)
        };

        _contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(16)
        };
        contentWrapper.Controls.Add(_contentPanel);
        mainLayout.Controls.Add(contentWrapper, 1, 1);

        var statusStrip = new StatusStrip
        {
            BackColor = UITheme.Background,
            Dock = DockStyle.Fill
        };
        _lblStatus = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            ForeColor = UITheme.TextSecondary,
            AutoSize = true
        };
        statusStrip.Items.Add(new ToolStripControlHost(_lblStatus));
        mainLayout.SetColumnSpan(statusStrip, 2);
        mainLayout.Controls.Add(statusStrip, 0, 2);

        Controls.Add(mainLayout);

        SetSelectedNavButton(btnUsers);
        ShowForm(new UserManagementForm(_grpcClient));
    }

    private void SidePanel_Paint(object? sender, PaintEventArgs e)
    {
        if (_sidebarPen != null && sender is Panel sidePanel)
        {
            e.Graphics.DrawLine(_sidebarPen, sidePanel.Width - 1, 0, sidePanel.Width - 1, sidePanel.Height);
        }
    }

    private Button CreateNavButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = UITheme.TextPrimary,
            Font = UITheme.BodyFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            Margin = new Padding(0),
            Height = 48
        };
        btn.FlatAppearance.BorderSize = 0;

        btn.MouseEnter += (s, e) =>
        {
            if (btn != _selectedNavButton)
                btn.BackColor = UITheme.Background;
        };
        btn.MouseLeave += (s, e) =>
        {
            if (btn != _selectedNavButton)
                btn.BackColor = Color.White;
        };

        return btn;
    }

    private void SetSelectedNavButton(Button btn)
    {
        if (_selectedNavBorder != null)
        {
            if (_selectedNavButton?.Parent != null)
            {
                _selectedNavButton.Parent.Controls.Remove(_selectedNavBorder);
            }
            _selectedNavBorder.Dispose();
            _selectedNavBorder = null;
        }
        if (_selectedNavButton != null)
        {
            _selectedNavButton.BackColor = Color.White;
        }

        _selectedNavButton = btn;
        btn.BackColor = Color.FromArgb(235, 245, 255);

        if (btn.Parent != null)
        {
            _selectedNavBorder = new Panel
            {
                BackColor = UITheme.Accent,
                Size = new Size(3, btn.Height),
                Location = new Point(btn.Left, btn.Top)
            };
            btn.Parent.Controls.Add(_selectedNavBorder);
            _selectedNavBorder.BringToFront();
        }
    }

    private void ShowForm(Form form)
    {
        _currentChildForm?.Dispose();
        _currentChildForm = form;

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
        _currentChildForm?.Dispose();
        _sidebarPen?.Dispose();
        _grpcClient?.Dispose();
        UITheme.DisposeResources();
        base.OnFormClosing(e);
    }
}
