using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class CallbackManagementForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;

    private TextBox _txtAppId = null!;
    private TextBox _txtAppSecret = null!;
    private TextBox _txtCallbackUrl = null!;
    private TextBox _txtTtl = null!;
    private Button _btnRegister = null!;

    private Label _lblResult = null!;

    public CallbackManagementForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "回调URL管理";
        Size = new Size(860, 580);
        BackColor = UITheme.Background;

        var cardRegister = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 12),
            Size = new Size(820, 320)
        };

        var lblTitle = new Label
        {
            Text = "回调URL注册",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardRegister.Controls.Add(lblTitle);

        var lblDescription = new Label
        {
            Text = "注册回调URL用于接收事件通知，设置TTL（生存时间）控制过期时间",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 40),
            AutoSize = true
        };
        cardRegister.Controls.Add(lblDescription);

        cardRegister.Controls.Add(new Label
        {
            Text = "AppId",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 80),
            AutoSize = true
        });
        _txtAppId = UITheme.CreateTextBox();
        _txtAppId.Location = new Point(100, 77);
        _txtAppId.Size = new Size(300, 28);
        cardRegister.Controls.Add(_txtAppId);

        cardRegister.Controls.Add(new Label
        {
            Text = "AppSecret",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 120),
            AutoSize = true
        });
        _txtAppSecret = UITheme.CreateTextBox();
        _txtAppSecret.Location = new Point(100, 117);
        _txtAppSecret.Size = new Size(300, 28);
        _txtAppSecret.UseSystemPasswordChar = true;
        cardRegister.Controls.Add(_txtAppSecret);

        cardRegister.Controls.Add(new Label
        {
            Text = "回调URL",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 160),
            AutoSize = true
        });
        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Location = new Point(100, 157);
        _txtCallbackUrl.Size = new Size(520, 28);
        cardRegister.Controls.Add(_txtCallbackUrl);

        cardRegister.Controls.Add(new Label
        {
            Text = "TTL (秒)",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 200),
            AutoSize = true
        });
        _txtTtl = UITheme.CreateTextBox();
        _txtTtl.Location = new Point(100, 197);
        _txtTtl.Size = new Size(150, 28);
        _txtTtl.Text = "3600";
        cardRegister.Controls.Add(_txtTtl);

        _btnRegister = UITheme.CreatePrimaryButton("注册回调");
        _btnRegister.Location = new Point(100, 245);
        _btnRegister.Size = new Size(120, 36);
        _btnRegister.Click += BtnRegister_Click;
        cardRegister.Controls.Add(_btnRegister);

        Controls.Add(cardRegister);

        var cardResult = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 350),
            Size = new Size(820, 160)
        };

        var lblResultTitle = new Label
        {
            Text = "注册结果",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardResult.Controls.Add(lblResultTitle);

        _lblResult = new Label
        {
            Text = "等待注册...",
            Font = UITheme.BodyFont,
            ForeColor = UITheme.TextSecondary,
            Location = new Point(16, 50),
            Size = new Size(780, 90),
            AutoSize = false
        };
        cardResult.Controls.Add(_lblResult);

        Controls.Add(cardResult);
    }

    private async void BtnRegister_Click(object? sender, EventArgs e)
    {
        var appId = _txtAppId.Text.Trim();
        var appSecret = _txtAppSecret.Text.Trim();
        var callbackUrl = _txtCallbackUrl.Text.Trim();
        var ttlText = _txtTtl.Text.Trim();

        if (string.IsNullOrEmpty(appId))
        {
            MessageBox.Show("AppId 不能为空", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (string.IsNullOrEmpty(appSecret))
        {
            MessageBox.Show("AppSecret 不能为空", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (string.IsNullOrEmpty(callbackUrl))
        {
            MessageBox.Show("回调URL 不能为空", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!int.TryParse(ttlText, out var ttlSeconds) || ttlSeconds <= 0)
        {
            MessageBox.Show("TTL 必须是大于0的整数", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnRegister.Enabled = false;
        _btnRegister.Text = "注册中...";
        _lblResult.Text = "正在注册回调URL...";
        _lblResult.ForeColor = UITheme.TextSecondary;

        try
        {
            var (success, message, expiresAt) = await _grpcClient.RegisterCallbackAsync(appId, appSecret, callbackUrl, ttlSeconds);

            if (success)
            {
                var expiresAtDateTime = DateTimeOffset.FromUnixTimeSeconds(expiresAt).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                _lblResult.Text = $"注册成功！\n过期时间: {expiresAtDateTime}";
                _lblResult.ForeColor = UITheme.Success;
            }
            else
            {
                _lblResult.Text = $"注册失败: {message}";
                _lblResult.ForeColor = UITheme.Error;
            }
        }
        catch (Exception ex)
        {
            _lblResult.Text = $"注册异常: {ex.Message}";
            _lblResult.ForeColor = UITheme.Error;
        }
        finally
        {
            _btnRegister.Enabled = true;
            _btnRegister.Text = "注册回调";
        }
    }
}
