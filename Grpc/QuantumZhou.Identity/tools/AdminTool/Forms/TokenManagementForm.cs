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
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Padding = new Padding(12);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UITheme.Background
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        var cardRevoke = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Margin = new Padding(0, 0, 0, 8)
        };

        var revokeLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            BackColor = Color.White
        };
        revokeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        revokeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        revokeLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        revokeLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        revokeLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        revokeLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        revokeLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var lblTitle = new Label
        {
            Text = "刷新令牌管理",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        revokeLayout.SetColumnSpan(lblTitle, 3);
        revokeLayout.Controls.Add(lblTitle, 0, 0);

        var lblDescription = new Label
        {
            Text = "刷新令牌（Refresh Token）用于获取新的访问令牌。吊销令牌将使该刷新令牌立即失效，用户需要重新登录。",
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        revokeLayout.SetColumnSpan(lblDescription, 3);
        revokeLayout.Controls.Add(lblDescription, 0, 1);

        revokeLayout.Controls.Add(new Label { Text = "刷新令牌", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        _txtRefreshToken = UITheme.CreateTextBox();
        _txtRefreshToken.Dock = DockStyle.Fill;
        _txtRefreshToken.Multiline = true;
        _txtRefreshToken.ScrollBars = ScrollBars.Vertical;
        _txtRefreshToken.Margin = new Padding(4, 4, 8, 4);
        revokeLayout.SetColumnSpan(_txtRefreshToken, 2);
        revokeLayout.Controls.Add(_txtRefreshToken, 1, 2);

        _btnRevoke = UITheme.CreatePrimaryButton("吊销令牌");
        _btnRevoke.Size = new Size(120, 36);
        _btnRevoke.Click += BtnRevoke_Click;
        revokeLayout.Controls.Add(_btnRevoke, 0, 3);

        _lblResult = new Label
        {
            Text = "",
            Font = UITheme.BodyFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        revokeLayout.SetColumnSpan(_lblResult, 2);
        revokeLayout.Controls.Add(_lblResult, 1, 3);

        cardRevoke.Controls.Add(revokeLayout);
        mainLayout.Controls.Add(cardRevoke, 0, 0);

        var cardLog = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16)
        };

        var logLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White
        };
        logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblLogTitle = new Label
        {
            Text = "操作日志",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        logLayout.Controls.Add(lblLogTitle, 0, 0);

        _lstLog = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = UITheme.MonoFont,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false
        };
        logLayout.Controls.Add(_lstLog, 0, 1);

        cardLog.Controls.Add(logLayout);
        mainLayout.Controls.Add(cardLog, 0, 1);

        Controls.Add(mainLayout);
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
                _lblResult.Text = "吊销成功";
                _lblResult.ForeColor = UITheme.Success;
                _txtRefreshToken.Clear();
            }
            else
            {
                _lblResult.Text = message;
                _lblResult.ForeColor = UITheme.Error;
            }

            var tokenPreview = token.Length > 8 ? token.Substring(0, 8) + "..." : token;
            var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {tokenPreview} | {(success ? "成功" : "失败")}";
            _lstLog.Items.Insert(0, logEntry);
        }
        catch (Exception ex)
        {
            _lblResult.Text = $"操作异常: {ex.Message}";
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
