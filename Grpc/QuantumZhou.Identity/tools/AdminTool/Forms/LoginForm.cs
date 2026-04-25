using System;
using System.Drawing;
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
        Text = "QuantumZhou Identity 管理工具 - 连接配置";
        Size = new Size(560, 520);
        MinimumSize = new Size(480, 420);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Padding = new Padding(20);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UITheme.Background
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var topPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.PrimaryDark
        };

        var topLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

        var lblBrand = new Label
        {
            Text = "QuantumZhou Identity",
            Font = UITheme.TitleFont,
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomCenter
        };

        var lblSubBrand = new Label
        {
            Text = "管理工具",
            Font = UITheme.SubTitleFont,
            ForeColor = Color.FromArgb(200, 200, 200),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopCenter
        };

        topLayout.Controls.Add(lblBrand, 0, 0);
        topLayout.Controls.Add(lblSubBrand, 0, 1);
        topPanel.Controls.Add(topLayout);
        mainLayout.Controls.Add(topPanel, 0, 0);

        var cardPanel = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            Margin = new Padding(0, 20, 0, 0)
        };

        var cardLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 6,
            BackColor = Color.White
        };
        cardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
        cardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        cardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblTitle = new Label
        {
            Text = "服务连接配置",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cardLayout.SetColumnSpan(lblTitle, 3);
        cardLayout.Controls.Add(lblTitle, 0, 0);

        var lblServer = new Label
        {
            Text = "服务地址",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cardLayout.Controls.Add(lblServer, 0, 1);

        _txtServerAddress = UITheme.CreateTextBox();
        _txtServerAddress.Dock = DockStyle.Fill;
        _txtServerAddress.Text = "http://localhost:5001";
        _txtServerAddress.Margin = new Padding(4, 6, 4, 6);
        cardLayout.SetColumnSpan(_txtServerAddress, 2);
        cardLayout.Controls.Add(_txtServerAddress, 1, 1);

        var lblAppId = new Label
        {
            Text = "App ID",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cardLayout.Controls.Add(lblAppId, 0, 2);

        _txtAppId = UITheme.CreateTextBox();
        _txtAppId.Dock = DockStyle.Fill;
        _txtAppId.Margin = new Padding(4, 6, 4, 6);
        cardLayout.SetColumnSpan(_txtAppId, 2);
        cardLayout.Controls.Add(_txtAppId, 1, 2);

        var lblAppSecret = new Label
        {
            Text = "App Secret",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cardLayout.Controls.Add(lblAppSecret, 0, 3);

        _txtAppSecret = UITheme.CreateTextBox();
        _txtAppSecret.Dock = DockStyle.Fill;
        _txtAppSecret.UseSystemPasswordChar = true;
        _txtAppSecret.Margin = new Padding(4, 6, 4, 6);
        cardLayout.SetColumnSpan(_txtAppSecret, 2);
        cardLayout.Controls.Add(_txtAppSecret, 1, 3);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.White,
            Margin = new Padding(0, 8, 0, 0)
        };

        _btnConnect = UITheme.CreatePrimaryButton("连接并登录");
        _btnConnect.Size = new Size(120, 36);
        _btnConnect.Click += BtnConnect_Click;
        buttonPanel.Controls.Add(_btnConnect);

        _btnSaveConfig = UITheme.CreateSecondaryButton("保存配置");
        _btnSaveConfig.Size = new Size(120, 36);
        _btnSaveConfig.Margin = new Padding(12, 0, 0, 0);
        _btnSaveConfig.Click += BtnSaveConfig_Click;
        buttonPanel.Controls.Add(_btnSaveConfig);

        cardLayout.SetColumnSpan(buttonPanel, 2);
        cardLayout.Controls.Add(buttonPanel, 1, 4);

        _lblStatus = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextSecondary,
            TextAlign = ContentAlignment.TopLeft
        };
        cardLayout.SetColumnSpan(_lblStatus, 3);
        cardLayout.Controls.Add(_lblStatus, 0, 5);

        cardPanel.Controls.Add(cardLayout);
        mainLayout.Controls.Add(cardPanel, 0, 1);

        Controls.Add(mainLayout);

        _grpcClient = new IdentityGrpcClient();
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
            ShowStatus("请输入服务地址", Color.Red);
            return;
        }

        if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(appSecret))
        {
            ShowStatus("请输入 AppId 和 AppSecret", Color.Red);
            return;
        }

        _btnConnect.Enabled = false;
        _btnConnect.Text = "连接中...";
        ShowStatus("正在连接服务...", Color.Gray);

        try
        {
            _grpcClient.Connect(address);
            _grpcClient.AppId = appId;
            _grpcClient.AppSecret = appSecret;

            var (success, message) = await _grpcClient.TestConnectionAsync();

            if (success)
            {
                Logger.Info("Connection successful, opening main form");
                ShowStatus("连接成功！", Color.Green);
                await Task.Delay(500);

                var mainForm = new MainForm(_grpcClient);
                mainForm.FormClosed += (s, args) => Close();
                Hide();
                mainForm.Show();
            }
            else
            {
                Logger.Warn($"Connection failed: {message}");
                ShowStatus(message, Color.Red);
            }
        }
        catch (ObjectDisposedException ex)
        {
            Logger.Error("Client was disposed during connect", ex);
            ShowStatus("客户端已释放，请重启应用", Color.Red);
        }
        catch (Exception ex)
        {
            Logger.Error($"Unexpected connect error: {ex.Message}", ex);
            ShowStatus($"连接异常: {ex.Message}", Color.Red);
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
                ShowStatus(error, Color.Red);
                return;
            }

            SettingsManager.Save(settings);
            Program.Settings = settings;
            Logger.Info("Configuration saved");
            ShowStatus("配置已保存", Color.Green);
        }
        catch (Exception ex)
        {
            Logger.Error($"Failed to save config: {ex.Message}", ex);
            ShowStatus($"保存失败: {ex.Message}", Color.Red);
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
