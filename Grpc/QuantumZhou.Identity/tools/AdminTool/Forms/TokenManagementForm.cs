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
        Size = new Size(860, 580);
        BackColor = UITheme.Background;

        var cardRevoke = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 12),
            Size = new Size(820, 260)
        };

        var lblTitle = new Label
        {
            Text = "刷新令牌管理",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardRevoke.Controls.Add(lblTitle);

        var lblDescription = new Label
        {
            Text = "刷新令牌（Refresh Token）用于获取新的访问令牌。吊销令牌将使该刷新令牌立即失效，用户需要重新登录。",
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 42),
            Size = new Size(780, 40),
            AutoSize = false
        };
        cardRevoke.Controls.Add(lblDescription);

        cardRevoke.Controls.Add(new Label { Text = "刷新令牌", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(16, 95), AutoSize = true });
        _txtRefreshToken = UITheme.CreateTextBox();
        _txtRefreshToken.Location = new Point(16, 118);
        _txtRefreshToken.Size = new Size(780, 80);
        _txtRefreshToken.Multiline = true;
        _txtRefreshToken.ScrollBars = ScrollBars.Vertical;
        cardRevoke.Controls.Add(_txtRefreshToken);

        _btnRevoke = UITheme.CreatePrimaryButton("吊销令牌");
        _btnRevoke.Location = new Point(16, 210);
        _btnRevoke.Size = new Size(120, 36);
        _btnRevoke.Click += BtnRevoke_Click;
        cardRevoke.Controls.Add(_btnRevoke);

        _lblResult = new Label
        {
            Text = "",
            Font = UITheme.BodyFont,
            Location = new Point(156, 216),
            Size = new Size(640, 28),
            AutoSize = false
        };
        cardRevoke.Controls.Add(_lblResult);

        Controls.Add(cardRevoke);

        var cardLog = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 290),
            Size = new Size(820, 250)
        };

        var lblLogTitle = new Label
        {
            Text = "操作日志",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardLog.Controls.Add(lblLogTitle);

        _lstLog = new ListBox
        {
            Location = new Point(16, 42),
            Size = new Size(788, 190),
            Font = UITheme.MonoFont,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false
        };
        cardLog.Controls.Add(_lstLog);

        Controls.Add(cardLog);
    }

    private async void BtnRevoke_Click(object? sender, EventArgs e)
    {
        var token = _txtRefreshToken.Text.Trim();

        if (string.IsNullOrEmpty(token))
        {
            MessageBox.Show("请输入刷新令牌", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
