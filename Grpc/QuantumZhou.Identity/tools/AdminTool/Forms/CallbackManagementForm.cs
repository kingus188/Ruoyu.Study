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
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 65F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 35F));

        var cardRegister = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Margin = new Padding(0, 0, 0, 8)
        };

        var registerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 6,
            BackColor = Color.White
        };
        registerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        registerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        registerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        registerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var lblTitle = new Label
        {
            Text = "回调URL注册",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        registerLayout.SetColumnSpan(lblTitle, 4);
        registerLayout.Controls.Add(lblTitle, 0, 0);

        var lblDescription = new Label
        {
            Text = "注册回调URL用于接收事件通知，设置TTL（生存时间）控制过期时间",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        registerLayout.SetColumnSpan(lblDescription, 4);
        registerLayout.Controls.Add(lblDescription, 0, 1);

        registerLayout.Controls.Add(new Label { Text = "AppId", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        _txtAppId = UITheme.CreateTextBox();
        _txtAppId.Dock = DockStyle.Fill;
        _txtAppId.Margin = new Padding(4, 4, 8, 4);
        registerLayout.Controls.Add(_txtAppId, 1, 2);

        registerLayout.Controls.Add(new Label { Text = "AppSecret", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 2);
        _txtAppSecret = UITheme.CreateTextBox();
        _txtAppSecret.Dock = DockStyle.Fill;
        _txtAppSecret.UseSystemPasswordChar = true;
        _txtAppSecret.Margin = new Padding(4, 4, 4, 4);
        registerLayout.Controls.Add(_txtAppSecret, 3, 2);

        registerLayout.Controls.Add(new Label { Text = "回调URL", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Dock = DockStyle.Fill;
        _txtCallbackUrl.Margin = new Padding(4, 4, 4, 4);
        registerLayout.SetColumnSpan(_txtCallbackUrl, 3);
        registerLayout.Controls.Add(_txtCallbackUrl, 1, 3);

        registerLayout.Controls.Add(new Label { Text = "TTL (秒)", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        _txtTtl = UITheme.CreateTextBox();
        _txtTtl.Dock = DockStyle.Fill;
        _txtTtl.Text = "3600";
        _txtTtl.Margin = new Padding(4, 4, 8, 4);
        registerLayout.Controls.Add(_txtTtl, 1, 4);

        _btnRegister = UITheme.CreatePrimaryButton("注册回调");
        _btnRegister.Size = new Size(120, 36);
        _btnRegister.Click += BtnRegister_Click;
        registerLayout.SetColumnSpan(_btnRegister, 2);
        registerLayout.Controls.Add(_btnRegister, 0, 5);

        cardRegister.Controls.Add(registerLayout);
        mainLayout.Controls.Add(cardRegister, 0, 0);

        var cardResult = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16)
        };

        var resultLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White
        };
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblResultTitle = new Label
        {
            Text = "注册结果",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        resultLayout.Controls.Add(lblResultTitle, 0, 0);

        _lblResult = new Label
        {
            Text = "等待注册...",
            Font = UITheme.BodyFont,
            ForeColor = UITheme.TextSecondary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft
        };
        resultLayout.Controls.Add(_lblResult, 0, 1);

        cardResult.Controls.Add(resultLayout);
        mainLayout.Controls.Add(cardResult, 0, 1);

        Controls.Add(mainLayout);
    }

    private async void BtnRegister_Click(object? sender, EventArgs e)
    {
        var appId = _txtAppId.Text.Trim();
        var appSecret = _txtAppSecret.Text.Trim();
        var callbackUrl = _txtCallbackUrl.Text.Trim();
        var ttlText = _txtTtl.Text.Trim();

        if (string.IsNullOrEmpty(appId))
        {
            UiHelper.ShowWarning("AppId 不能为空", "验证失败");
            return;
        }

        if (string.IsNullOrEmpty(appSecret))
        {
            UiHelper.ShowWarning("AppSecret 不能为空", "验证失败");
            return;
        }

        if (string.IsNullOrEmpty(callbackUrl))
        {
            UiHelper.ShowWarning("回调URL 不能为空", "验证失败");
            return;
        }

        if (!int.TryParse(ttlText, out var ttlSeconds) || ttlSeconds <= 0)
        {
            UiHelper.ShowWarning("TTL 必须是大于0的整数", "验证失败");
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
