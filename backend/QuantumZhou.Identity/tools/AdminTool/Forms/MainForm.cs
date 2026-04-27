using System;
using System.Drawing;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class MainForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;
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
        Size = UITheme.Scale(new Size(900, 640));
        MinimumSize = UITheme.Scale(new Size(720, 520));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = true;
        FormBorderStyle = FormBorderStyle.Sizable;
        Padding = UITheme.Scale(new Padding(24));

        var rootPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(0)
        };
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(80F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(24F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(36F)));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };

        var iconPanel = UiHelper.CreateIconPanel("🔐", UITheme.AccentLight, UITheme.Accent, UITheme.Scale(56));
        iconPanel.Dock = DockStyle.Left;
        iconPanel.Margin = new Padding(0, 0, UITheme.Scale(16), 0);

        var titlePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };

        var lblTitle = new Label
        {
            Text = "QuantumZhou Identity",
            Font = UITheme.TitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Top
        };
        var lblSubTitle = new Label
        {
            Text = "管理控制台",
            Font = UITheme.BodyFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, UITheme.Scale(4), 0, 0)
        };
        titlePanel.Controls.Add(lblSubTitle);
        titlePanel.Controls.Add(lblTitle);

        headerPanel.Controls.Add(titlePanel);
        headerPanel.Controls.Add(iconPanel);
        rootPanel.Controls.Add(headerPanel, 0, 0);

        var divider = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Border,
            Height = 1,
            Margin = new Padding(0, UITheme.Scale(8), 0, UITheme.Scale(8))
        };
        rootPanel.Controls.Add(divider, 0, 1);

        var cardsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(0),
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        cardsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        cardsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        cardsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        cardsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        cardsPanel.Controls.Add(CreateNavCard("👤 用户管理", "创建、查询和管理系统用户", UITheme.Accent, () => OpenModal(new UserManagementForm(_grpcClient))), 0, 0);
        cardsPanel.Controls.Add(CreateNavCard("📱 应用注册", "注册新应用并获取凭证", UITheme.Success, () => OpenModal(new AppRegistrationForm(_grpcClient))), 1, 0);
        cardsPanel.Controls.Add(CreateNavCard("🔗 回调管理", "注册和管理回调URL", UITheme.Warning, () => OpenModal(new CallbackManagementForm(_grpcClient))), 0, 1);
        cardsPanel.Controls.Add(CreateNavCard("🔑 令牌管理", "吊销刷新令牌", UITheme.Error, () => OpenModal(new TokenManagementForm(_grpcClient))), 1, 1);

        rootPanel.Controls.Add(cardsPanel, 0, 2);

        var statusPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            Height = UITheme.Scale(36)
        };
        _lblStatus = new Label
        {
            Text = $"已连接: {_grpcClient.ServerAddress}",
            ForeColor = UITheme.TextSecondary,
            Font = UITheme.SmallFont,
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var statusIndicator = UITheme.CreateStatusIndicator(true);
        statusIndicator.Dock = DockStyle.Left;
        statusIndicator.Margin = new Padding(0, UITheme.Scale(10), UITheme.Scale(8), UITheme.Scale(10));
        statusPanel.Controls.Add(_lblStatus);
        statusPanel.Controls.Add(statusIndicator);
        rootPanel.Controls.Add(statusPanel, 0, 3);

        Controls.Add(rootPanel);
    }

    private Panel CreateNavCard(string title, string description, Color accentColor, Action onClick)
    {
        var card = new Panel
        {
            BackColor = UITheme.CardBackground,
            Dock = DockStyle.Fill,
            Padding = UITheme.Scale(new Padding(20)),
            Margin = UITheme.Scale(new Padding(8)),
            Cursor = Cursors.Hand
        };
        card.Paint += (sender, e) =>
        {
            UITheme.DrawRoundedBorder(e.Graphics, card.ClientRectangle, UITheme.Border, 1, UITheme.Scale(12));
            UITheme.DrawCardShadow(e.Graphics, card.ClientRectangle, UITheme.Scale(12));
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UITheme.CardBackground
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(28F)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var accentBar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = accentColor,
            Height = UITheme.Scale(4),
            Margin = new Padding(0, 0, 0, UITheme.Scale(12))
        };
        layout.Controls.Add(accentBar, 0, 0);

        var lblTitle = new Label
        {
            Text = title,
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        layout.Controls.Add(lblTitle, 0, 1);

        var lblDesc = new Label
        {
            Text = description,
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        layout.Controls.Add(lblDesc, 0, 2);

        card.Controls.Add(layout);

        card.MouseEnter += (s, e) =>
        {
            card.BackColor = UITheme.SidebarHover;
            foreach (Control c in card.Controls) c.BackColor = UITheme.SidebarHover;
        };
        card.MouseLeave += (s, e) =>
        {
            card.BackColor = UITheme.CardBackground;
            foreach (Control c in card.Controls) c.BackColor = UITheme.CardBackground;
        };
        card.Click += (s, e) => onClick();
        foreach (Control c in layout.Controls)
        {
            c.Click += (s, e) => onClick();
            c.MouseEnter += (s, e) =>
            {
                card.BackColor = UITheme.SidebarHover;
                foreach (Control cc in card.Controls) cc.BackColor = UITheme.SidebarHover;
            };
            c.MouseLeave += (s, e) =>
            {
                card.BackColor = UITheme.CardBackground;
                foreach (Control cc in card.Controls) cc.BackColor = UITheme.CardBackground;
            };
        }

        return card;
    }

    private void OpenModal(Form form)
    {
        form.StartPosition = FormStartPosition.CenterParent;
        form.ShowDialog(this);
        form.Dispose();
    }

    private void UpdateStatusBar()
    {
        _lblStatus.Text = $"已连接: {_grpcClient.ServerAddress} | AppId: {_grpcClient.AppId}";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grpcClient?.Dispose();
        UITheme.DisposeResources();
        base.OnFormClosing(e);
    }
}
