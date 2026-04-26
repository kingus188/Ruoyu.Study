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
        Size = new Size(1200, 800);
        MinimumSize = new Size(960, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        WindowState = FormWindowState.Maximized;

        var statusStrip = new StatusStrip
        {
            BackColor = UITheme.Background,
            Dock = DockStyle.Bottom
        };
        _lblStatus = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            ForeColor = UITheme.TextSecondary,
            AutoSize = true
        };
        statusStrip.Items.Add(new ToolStripControlHost(_lblStatus));
        Controls.Add(statusStrip);

        var headerPanel = new Panel
        {
            BackColor = UITheme.PrimaryDark,
            Dock = DockStyle.Top,
            Height = 64
        };

        var lblTitle = new Label
        {
            Text = "QuantumZhou Identity 管理工具",
            Font = new Font(UITheme.BodyFont.FontFamily, UITheme.BodyFont.Size + 2, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(24, 20)
        };

        var statusIndicator = UITheme.CreateStatusIndicator(true);
        statusIndicator.Location = new Point(headerPanel.Width - 320, 26);
        statusIndicator.Anchor = AnchorStyles.Right;

        var lblConnection = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            Font = UITheme.BodyFont,
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(headerPanel.Width - 300, 22),
            Anchor = AnchorStyles.Right
        };

        headerPanel.Controls.Add(lblTitle);
        headerPanel.Controls.Add(statusIndicator);
        headerPanel.Controls.Add(lblConnection);
        Controls.Add(headerPanel);

        var mainContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };
        Controls.Add(mainContainer);

        var sidePanel = new Panel
        {
            BackColor = UITheme.CardBackground,
            Dock = DockStyle.Left,
            Width = 220
        };
        sidePanel.Paint += SidePanel_Paint;

        var lblNav = new Label
        {
            Text = "功能导航",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(20, 20)
        };
        sidePanel.Controls.Add(lblNav);

        var btnUsers = CreateNavButton("用户管理", 60);
        btnUsers.Click += (s, e) =>
        {
            SetSelectedNavButton(btnUsers);
            ShowForm(new UserManagementForm(_grpcClient));
        };
        sidePanel.Controls.Add(btnUsers);

        var btnApps = CreateNavButton("应用注册", 116);
        btnApps.Click += (s, e) =>
        {
            SetSelectedNavButton(btnApps);
            ShowForm(new AppRegistrationForm(_grpcClient));
        };
        sidePanel.Controls.Add(btnApps);

        var btnCallbacks = CreateNavButton("回调管理", 172);
        btnCallbacks.Click += (s, e) =>
        {
            SetSelectedNavButton(btnCallbacks);
            ShowForm(new CallbackManagementForm(_grpcClient));
        };
        sidePanel.Controls.Add(btnCallbacks);

        var btnTokens = CreateNavButton("令牌管理", 228);
        btnTokens.Click += (s, e) =>
        {
            SetSelectedNavButton(btnTokens);
            ShowForm(new TokenManagementForm(_grpcClient));
        };
        sidePanel.Controls.Add(btnTokens);

        mainContainer.Controls.Add(sidePanel);

        _contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            Padding = new Padding(16),
            AutoScroll = true
        };
        mainContainer.Controls.Add(_contentPanel);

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

    private Button CreateNavButton(string text, int top)
    {
        var btn = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = UITheme.TextPrimary,
            Font = UITheme.BodyFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(20, 0, 0, 0),
            Location = new Point(0, top),
            Size = new Size(220, 48),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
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
                Size = new Size(4, btn.Height),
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
        form.AutoScroll = true;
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
