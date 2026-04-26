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
    private Panel? _selectedNavIndicator;
    private Form? _currentChildForm;
    private Pen? _sidebarPen;

    public MainForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        _sidebarPen = new Pen(UITheme.Border);
        InitializeComponent();
        UpdateStatusBar();
    }

    private void InitializeComponent()
    {
        Text = "QuantumZhou Identity 管理工具";
        Size = new Size(1280, 840);
        MinimumSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        WindowState = FormWindowState.Maximized;

        var statusStrip = new StatusStrip
        {
            BackColor = UITheme.Background,
            Dock = DockStyle.Bottom,
            Height = 28,
            Padding = new Padding(8, 4, 8, 4)
        };
        _lblStatus = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            ForeColor = UITheme.TextSecondary,
            Font = UITheme.SmallFont,
            AutoSize = true
        };
        statusStrip.Items.Add(new ToolStripControlHost(_lblStatus));
        Controls.Add(statusStrip);

        var headerPanel = new Panel
        {
            BackColor = UITheme.PrimaryDark,
            Dock = DockStyle.Top,
            Height = 60
        };

        var lblTitle = new Label
        {
            Text = "QuantumZhou Identity 管理工具",
            Font = new Font(UITheme.BodyFont.FontFamily, 14, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(20, 18)
        };

        var statusIndicator = UITheme.CreateStatusIndicator(true);
        statusIndicator.Location = new Point(headerPanel.Width - 280, 24);
        statusIndicator.Anchor = AnchorStyles.Right;

        var lblConnection = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            Font = UITheme.SmallFont,
            ForeColor = Color.FromArgb(200, 210, 230),
            AutoSize = true,
            Location = new Point(headerPanel.Width - 260, 20),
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
            BackColor = UITheme.SidebarBg,
            Dock = DockStyle.Left,
            Width = 240,
            Padding = new Padding(0, 16, 0, 16)
        };
        sidePanel.Paint += SidePanel_Paint;

        var lblNav = new Label
        {
            Text = "功能导航",
            Font = new Font(UITheme.LabelFont.FontFamily, 10, FontStyle.Bold),
            ForeColor = UITheme.TextMuted,
            AutoSize = true,
            Location = new Point(20, 8),
            Margin = new Padding(0, 0, 0, 8)
        };
        sidePanel.Controls.Add(lblNav);

        var navItems = new[]
        {
            ("👤 用户管理", typeof(UserManagementForm)),
            ("📱 应用注册", typeof(AppRegistrationForm)),
            ("🔗 回调管理", typeof(CallbackManagementForm)),
            ("🔑 令牌管理", typeof(TokenManagementForm))
        };

        int navTop = 40;
        foreach (var (text, formType) in navItems)
        {
            var btn = CreateNavButton(text, navTop);
            btn.Tag = formType;
            btn.Click += (s, e) =>
            {
                SetSelectedNavButton(btn);
                var form = (Form?)Activator.CreateInstance(formType, _grpcClient);
                if (form != null)
                    ShowForm(form);
            };
            sidePanel.Controls.Add(btn);
            navTop += 52;
        }

        mainContainer.Controls.Add(sidePanel);

        _contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            Padding = new Padding(20),
            AutoScroll = true
        };
        mainContainer.Controls.Add(_contentPanel);

        if (sidePanel.Controls.Count > 1)
        {
            var firstBtn = sidePanel.Controls[1] as Button;
            if (firstBtn != null)
            {
                SetSelectedNavButton(firstBtn);
                ShowForm(new UserManagementForm(_grpcClient));
            }
        }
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
            BackColor = Color.Transparent,
            ForeColor = UITheme.TextPrimary,
            Font = new Font(UITheme.BodyFont.FontFamily, 12, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            Location = new Point(12, top),
            Size = new Size(216, 44),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;

        btn.MouseEnter += (s, e) =>
        {
            if (btn != _selectedNavButton)
                btn.BackColor = UITheme.SidebarHover;
        };
        btn.MouseLeave += (s, e) =>
        {
            if (btn != _selectedNavButton)
                btn.BackColor = Color.Transparent;
        };

        return btn;
    }

    private void SetSelectedNavButton(Button btn)
    {
        if (_selectedNavIndicator != null)
        {
            if (_selectedNavButton?.Parent != null)
            {
                _selectedNavButton.Parent.Controls.Remove(_selectedNavIndicator);
            }
            _selectedNavIndicator.Dispose();
            _selectedNavIndicator = null;
        }
        if (_selectedNavButton != null)
        {
            _selectedNavButton.BackColor = Color.Transparent;
            _selectedNavButton.ForeColor = UITheme.TextPrimary;
        }

        _selectedNavButton = btn;
        btn.BackColor = UITheme.SidebarSelected;
        btn.ForeColor = UITheme.Accent;

        if (btn.Parent != null)
        {
            _selectedNavIndicator = new Panel
            {
                BackColor = UITheme.Accent,
                Size = new Size(3, btn.Height - 8),
                Location = new Point(btn.Left, btn.Top + 4)
            };
            UITheme.SetRoundedRegion(_selectedNavIndicator, 2);
            btn.Parent.Controls.Add(_selectedNavIndicator);
            _selectedNavIndicator.BringToFront();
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
        _selectedNavIndicator?.Dispose();
        _sidebarPen?.Dispose();
        _grpcClient?.Dispose();
        UITheme.DisposeResources();
        base.OnFormClosing(e);
    }
}
