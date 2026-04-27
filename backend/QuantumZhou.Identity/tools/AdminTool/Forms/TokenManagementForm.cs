using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class TokenManagementForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;

    private TextBox _txtRefreshToken = null!;
    private Button _btnRevoke = null!;
    private Label _lblResult = null!;
    private ListBox _lstLog = null!;

    public TokenManagementForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "刷新令牌管理";
        Size = UITheme.Scale(new Size(720, 520));
        MinimumSize = UITheme.Scale(new Size(560, 400));
        StartPosition = FormStartPosition.CenterParent;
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
            RowCount = 3,
            Padding = new Padding(0)
        };
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(220F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };
        var lblHeader = new Label
        {
            Text = "🔑 刷新令牌管理",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft
        };
        headerPanel.Controls.Add(lblHeader);
        rootPanel.Controls.Add(headerPanel, 0, 0);

        var cardRevoke = UITheme.CreateModernCard();
        cardRevoke.Dock = DockStyle.Fill;
        cardRevoke.Padding = UITheme.Scale(new Padding(20));

        var revokeInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            BackColor = UITheme.CardBackground
        };
        revokeInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(100F)));
        revokeInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        revokeInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(140F)));
        revokeInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        revokeInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(36F)));
        revokeInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(90F)));
        revokeInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(50F)));

        var lblTitle = UiHelper.CreateFormTitle("刷新令牌管理");
        revokeInner.SetColumnSpan(lblTitle, 3);
        revokeInner.Controls.Add(lblTitle, 0, 0);

        var lblDescription = UiHelper.CreateFormDescription("刷新令牌（Refresh Token）用于获取新的访问令牌。吊销令牌将使该刷新令牌立即失效，用户需要重新登录。");
        revokeInner.SetColumnSpan(lblDescription, 3);
        revokeInner.Controls.Add(lblDescription, 0, 1);

        var lblRefreshToken = new Label { Text = "刷新令牌", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        revokeInner.Controls.Add(lblRefreshToken, 0, 2);

        _txtRefreshToken = UITheme.CreateTextBox();
        _txtRefreshToken.Multiline = true;
        _txtRefreshToken.ScrollBars = ScrollBars.Vertical;
        _txtRefreshToken.Dock = DockStyle.Fill;
        _txtRefreshToken.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        revokeInner.Controls.Add(_txtRefreshToken, 1, 2);

        _btnRevoke = UITheme.CreateDangerButton("吊销令牌");
        _btnRevoke.Dock = DockStyle.Fill;
        _btnRevoke.Click += BtnRevoke_Click;
        revokeInner.Controls.Add(_btnRevoke, 2, 2);

        _lblResult = new Label
        {
            Text = "",
            Font = UITheme.BodyFont,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        revokeInner.SetColumnSpan(_lblResult, 2);
        revokeInner.Controls.Add(_lblResult, 1, 3);

        cardRevoke.Controls.Add(revokeInner);
        rootPanel.Controls.Add(cardRevoke, 0, 1);

        var cardLog = UITheme.CreateModernCard();
        cardLog.Dock = DockStyle.Fill;
        cardLog.Padding = UITheme.Scale(new Padding(20));
        cardLog.Margin = new Padding(0, UITheme.Scale(12), 0, 0);

        var logInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UITheme.CardBackground
        };
        logInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        logInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblLogTitle = UiHelper.CreateFormTitle("操作日志");
        logInner.Controls.Add(lblLogTitle, 0, 0);

        _lstLog = new ListBox
        {
            Font = UITheme.MonoFont,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            ForeColor = UITheme.TextPrimary,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        logInner.Controls.Add(_lstLog, 0, 1);

        cardLog.Controls.Add(logInner);
        rootPanel.Controls.Add(cardLog, 0, 2);

        Controls.Add(rootPanel);
    }

    private async void BtnRevoke_Click(object? sender, EventArgs e)
    {
        var token = _txtRefreshToken.Text.Trim();

        if (string.IsNullOrEmpty(token))
        {
            UiHelper.ShowWarning("请输入刷新令牌", "验证失败");
            return;
        }

        _btnRevoke.Enabled = false;
        _btnRevoke.Text = "吊销中...";
        _lblResult.Text = "";

        try
        {
            var (success, message) = await _grpcClient.RevokeRefreshTokenAsync(token);

            if (success)
            {
                _lblResult.Text = "✅ 吊销成功";
                _lblResult.ForeColor = UITheme.Success;
                _txtRefreshToken.Clear();
            }
            else
            {
                _lblResult.Text = $"❌ {message}";
                _lblResult.ForeColor = UITheme.Error;
            }

            var tokenPreview = token.Length > 8 ? token.Substring(0, 8) + "..." : token;
            var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {tokenPreview} | {(success ? "成功" : "失败")}";
            _lstLog.Items.Insert(0, logEntry);
        }
        catch (Exception ex)
        {
            _lblResult.Text = $"❌ 操作异常: {ex.Message}";
            _lblResult.ForeColor = UITheme.Error;

            var tokenPreview = token.Length > 8 ? token.Substring(0, 8) + "..." : token;
            var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {tokenPreview} | 异常";
            _lstLog.Items.Insert(0, logEntry);
        }
        finally
        {
            _btnRevoke.Enabled = true;
            _btnRevoke.Text = "吊销令牌";
        }
    }
}
