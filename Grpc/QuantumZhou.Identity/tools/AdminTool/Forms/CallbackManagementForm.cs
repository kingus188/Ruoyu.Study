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
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;
        Padding = new Padding(16);

        var rootPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0)
        };
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 320F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 220F));

        var cardRegister = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(20)
        };

        var registerInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 5,
            BackColor = Color.White
        };
        registerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
        registerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        registerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100F));
        registerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        registerInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        registerInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
        registerInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
        registerInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));

        var lblTitle = new Label
        {
            Text = "回调URL注册",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        registerInner.SetColumnSpan(lblTitle, 4);
        registerInner.Controls.Add(lblTitle, 0, 0);

        var lblDescription = new Label
        {
            Text = "注册回调URL用于接收事件通知，设置TTL（生存时间）控制过期时间",
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        registerInner.SetColumnSpan(lblDescription, 4);
        registerInner.Controls.Add(lblDescription, 0, 1);

        var lblAppId = new Label { Text = "AppId", Font = UITheme.LabelFont, AutoSize = true, Dock = DockStyle.Fill };
        registerInner.Controls.Add(lblAppId, 0, 2);

        _txtAppId = UITheme.CreateTextBox();
        _txtAppId.Dock = DockStyle.Fill;
        registerInner.Controls.Add(_txtAppId, 1, 2);

        var lblAppSecret = new Label { Text = "AppSecret", Font = UITheme.LabelFont, AutoSize = true, Dock = DockStyle.Fill };
        registerInner.Controls.Add(lblAppSecret, 2, 2);

        _txtAppSecret = UITheme.CreateTextBox();
        _txtAppSecret.UseSystemPasswordChar = true;
        _txtAppSecret.Dock = DockStyle.Fill;
        registerInner.Controls.Add(_txtAppSecret, 3, 2);

        var lblCallbackUrl = new Label { Text = "回调URL", Font = UITheme.LabelFont, AutoSize = true, Dock = DockStyle.Fill };
        registerInner.Controls.Add(lblCallbackUrl, 0, 3);

        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Dock = DockStyle.Fill;
        registerInner.SetColumnSpan(_txtCallbackUrl, 3);
        registerInner.Controls.Add(_txtCallbackUrl, 1, 3);

        var lblTtl = new Label { Text = "TTL (秒)", Font = UITheme.LabelFont, AutoSize = true, Dock = DockStyle.Fill };
        registerInner.Controls.Add(lblTtl, 0, 4);

        _txtTtl = UITheme.CreateTextBox();
        _txtTtl.Text = "3600";
        _txtTtl.Dock = DockStyle.Fill;
        registerInner.Controls.Add(_txtTtl, 1, 4);

        _btnRegister = UITheme.CreatePrimaryButton("注册回调");
        _btnRegister.Dock = DockStyle.Left;
        _btnRegister.Size = new Size(140, 42);
        _btnRegister.Click += BtnRegister_Click;
        registerInner.Controls.Add(_btnRegister, 2, 4);
        registerInner.SetColumnSpan(_btnRegister, 2);

        cardRegister.Controls.Add(registerInner);
        rootPanel.Controls.Add(cardRegister, 0, 0);

        var cardResult = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(20),
            Margin = new Padding(0, 16, 0, 0)
        };

        var resultInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White
        };
        resultInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblResultTitle = new Label
        {
            Text = "注册结果",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        resultInner.Controls.Add(lblResultTitle, 0, 0);

        _lblResult = new Label
        {
            Text = "等待注册...",
            Font = UITheme.BodyFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        resultInner.Controls.Add(_lblResult, 0, 1);

        cardResult.Controls.Add(resultInner);
        rootPanel.Controls.Add(cardResult, 0, 1);

        Controls.Add(rootPanel);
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
