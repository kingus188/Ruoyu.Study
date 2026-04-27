using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Configuration;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class LoginForm : Form
{
    private TextBox _txtServerAddress = null!;
    private TextBox _txtAppId = null!;
    private TextBox _txtAppSecret = null!;
    private Button _btnConnect = null!;
    private Button _btnSaveConfig = null!;
    private Label _lblStatus = null!;
    private IdentityGrpcClient _grpcClient = null!;

    public LoginForm()
    {
        Logger.Info("LoginForm initialized");
        InitializeComponent();
        LoadConfiguration();
    }

    private void InitializeComponent()
    {
        Text = "QuantumZhou Identity 管理工具";
        Size = UITheme.Scale(new Size(560, 640));
        MinimumSize = UITheme.Scale(new Size(480, 520));
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;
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
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(100)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(40)));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background,
            Padding = new Padding(0, UITheme.Scale(16), 0, UITheme.Scale(8))
        };

        var iconPanel = UiHelper.CreateIconPanel("🔐", UITheme.AccentLight, UITheme.Accent, UITheme.Scale(56));
        iconPanel.Dock = DockStyle.Top;
        iconPanel.Margin = new Padding(0, 0, 0, UITheme.Scale(12));

        var lblBrand = new Label
        {
            Text = "QuantumZhou Identity",
            Font = UITheme.TitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Top,
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblSubBrand = new Label
        {
            Text = "管理工具登录",
            Font = UITheme.BodyFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Top,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = new Padding(0, UITheme.Scale(4), 0, 0)
        };

        var brandPanel = new Panel { Dock = DockStyle.Fill, BackColor = UITheme.Background };
        brandPanel.Controls.Add(lblSubBrand);
        brandPanel.Controls.Add(lblBrand);

        headerPanel.Controls.Add(brandPanel);
        headerPanel.Controls.Add(iconPanel);
        rootPanel.Controls.Add(headerPanel, 0, 0);

        var cardPanel = UITheme.CreateModernCard();
        cardPanel.Dock = DockStyle.Fill;
        cardPanel.Margin = UITheme.Scale(new Padding(8, 0, 8, 0));
        cardPanel.Padding = UITheme.Scale(new Padding(28, 24, 28, 24));

        var cardLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            BackColor = UITheme.CardBackground
        };
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(72F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(72F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(72F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(36F)));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblTitle = new Label
        {
            Text = "服务连接配置",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        cardLayout.Controls.Add(lblTitle, 0, 0);

        cardLayout.Controls.Add(CreateInputGroup("服务地址", "http://localhost:5001", out _txtServerAddress, false), 0, 1);
        cardLayout.Controls.Add(CreateInputGroup("App ID", "", out _txtAppId, false), 0, 2);
        cardLayout.Controls.Add(CreateInputGroup("App Secret", "", out _txtAppSecret, true), 0, 3);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = UITheme.CardBackground,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };

        _btnConnect = UITheme.CreatePrimaryButton("连接并登录");
        _btnConnect.Size = UITheme.Scale(new Size(140, 40));
        _btnConnect.Click += BtnConnect_Click;
        buttonPanel.Controls.Add(_btnConnect);

        _btnSaveConfig = UITheme.CreateSecondaryButton("保存配置");
        _btnSaveConfig.Size = UITheme.Scale(new Size(120, 40));
        _btnSaveConfig.Click += BtnSaveConfig_Click;
        buttonPanel.Controls.Add(_btnSaveConfig);

        cardLayout.Controls.Add(buttonPanel, 0, 4);

        _lblStatus = new Label
        {
            Text = "",
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        cardLayout.Controls.Add(_lblStatus, 0, 5);

        cardPanel.Controls.Add(cardLayout);
        rootPanel.Controls.Add(cardPanel, 0, 1);

        var footerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };
        var lblFooter = new Label
        {
            Text = "QuantumZhou Identity Admin Tool",
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextMuted,
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        footerPanel.Controls.Add(lblFooter);
        rootPanel.Controls.Add(footerPanel, 0, 2);

        Controls.Add(rootPanel);

        _grpcClient = new IdentityGrpcClient();
    }

    private Panel CreateInputGroup(string label, string placeholder, out TextBox textBox, bool isPassword)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.CardBackground
        };

        var lbl = new Label
        {
            Text = label,
            Font = UITheme.LabelFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, UITheme.Scale(4), 0, UITheme.Scale(4))
        };
        panel.Controls.Add(lbl);

        textBox = UITheme.CreateTextBox();
        textBox.Text = placeholder;
        textBox.Dock = DockStyle.Top;
        textBox.Height = UITheme.Scale(36);
        if (isPassword)
        {
            textBox.UseSystemPasswordChar = true;
        }
        panel.Controls.Add(textBox);

        return panel;
    }

    private void LoadConfiguration()
    {
        var settings = Program.Settings;
        _txtServerAddress.Text = settings.Connection.ServerAddress;
        _txtAppId.Text = settings.AdminCredentials.AppId;
        _txtAppSecret.Text = settings.AdminCredentials.AppSecret;
        Logger.Info($"Configuration loaded: Server={_txtServerAddress.Text}, AppId={_txtAppId.Text}");
    }

    private async void BtnConnect_Click(object? sender, EventArgs e)
    {
        var address = _txtServerAddress.Text.Trim();
        var appId = _txtAppId.Text.Trim();
        var appSecret = _txtAppSecret.Text.Trim();

        Logger.Info($"Attempting to connect: Address={address}, AppId={appId}");

        if (string.IsNullOrEmpty(address))
        {
            ShowStatus("请输入服务地址", UITheme.Error);
            return;
        }

        if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(appSecret))
        {
            ShowStatus("请输入 AppId 和 AppSecret", UITheme.Error);
            return;
        }

        _btnConnect.Enabled = false;
        _btnConnect.Text = "连接中...";
        ShowStatus("正在连接服务...", UITheme.TextSecondary);

        try
        {
            _grpcClient.Connect(address);
            _grpcClient.AppId = appId;
            _grpcClient.AppSecret = appSecret;

            var (success, message) = await _grpcClient.TestConnectionAsync();

            if (success)
            {
                Logger.Info("Connection successful, opening main form");
                ShowStatus("连接成功！", UITheme.Success);
                await Task.Delay(500);

                var mainForm = new MainForm(_grpcClient);
                mainForm.FormClosed += (s, args) => Close();
                Hide();
                mainForm.Show();
            }
            else
            {
                Logger.Warn($"Connection failed: {message}");
                ShowStatus(message, UITheme.Error);
            }
        }
        catch (ObjectDisposedException ex)
        {
            Logger.Error("Client was disposed during connect", ex);
            ShowStatus("客户端已释放，请重启应用", UITheme.Error);
        }
        catch (Exception ex)
        {
            Logger.Error($"Unexpected connect error: {ex.Message}", ex);
            ShowStatus($"连接异常: {ex.Message}", UITheme.Error);
        }
        finally
        {
            _btnConnect.Enabled = true;
            _btnConnect.Text = "连接并登录";
        }
    }

    private void BtnSaveConfig_Click(object? sender, EventArgs e)
    {
        try
        {
            var settings = new AppSettings
            {
                Connection = new ConnectionSettings
                {
                    ServerAddress = _txtServerAddress.Text.Trim()
                },
                AdminCredentials = new AdminCredentialsSettings
                {
                    AppId = _txtAppId.Text.Trim(),
                    AppSecret = _txtAppSecret.Text.Trim()
                }
            };

            var error = SettingsManager.Validate(settings);
            if (!string.IsNullOrEmpty(error))
            {
                ShowStatus(error, UITheme.Error);
                return;
            }

            SettingsManager.Save(settings);
            Program.Settings = settings;
            Logger.Info("Configuration saved");
            ShowStatus("配置已保存", UITheme.Success);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save config: {ex.Message}", ex);
            ShowStatus($"保存失败: {ex.Message}", UITheme.Error);
        }
    }

    private void ShowStatus(string message, Color color)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = color;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grpcClient?.Dispose();
        Logger.Info("LoginForm closing");
        base.OnFormClosing(e);
    }
}
