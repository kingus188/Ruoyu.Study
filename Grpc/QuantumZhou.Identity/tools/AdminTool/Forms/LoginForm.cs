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
        MinimumSize = new Size(460, 440);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;

        var topPanel = new Panel
        {
            BackColor = UITheme.PrimaryDark,
            Dock = DockStyle.Top,
            Height = 80
        };

        var lblBrand = new Label
        {
            Text = "QuantumZhou Identity",
            Font = UITheme.TitleFont,
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(0, 16),
        };

        var lblSubBrand = new Label
        {
            Text = "管理工具",
            Font = UITheme.SubTitleFont,
            ForeColor = Color.FromArgb(200, 200, 200),
            AutoSize = true,
            Location = new Point(0, 50),
        };

        topPanel.Controls.Add(lblSubBrand);
        topPanel.Controls.Add(lblBrand);
        CenterLabelInPanel(topPanel, lblBrand, 16);
        CenterLabelInPanel(topPanel, lblSubBrand, 50);

        var cardPanel = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(20, 96),
            Size = new Size(500, 380),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
        };

        var lblTitle = new Label
        {
            Text = "服务连接配置",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Location = new Point(24, 16)
        };

        var lblServer = new Label
        {
            Text = "服务地址",
            AutoSize = true,
            Location = new Point(24, 60)
        };

        _txtServerAddress = UITheme.CreateTextBox();
        _txtServerAddress.Text = "http://localhost:5001";
        _txtServerAddress.Location = new Point(24, 82);
        _txtServerAddress.Size = new Size(450, 28);
        _txtServerAddress.Anchor = AnchorStyles.Left | AnchorStyles.Right;

        var lblAppId = new Label
        {
            Text = "App ID",
            AutoSize = true,
            Location = new Point(24, 126)
        };

        _txtAppId = UITheme.CreateTextBox();
        _txtAppId.Location = new Point(24, 148);
        _txtAppId.Size = new Size(450, 28);
        _txtAppId.Anchor = AnchorStyles.Left | AnchorStyles.Right;

        var lblAppSecret = new Label
        {
            Text = "App Secret",
            AutoSize = true,
            Location = new Point(24, 192)
        };

        _txtAppSecret = UITheme.CreateTextBox();
        _txtAppSecret.UseSystemPasswordChar = true;
        _txtAppSecret.Location = new Point(24, 214);
        _txtAppSecret.Size = new Size(450, 28);
        _txtAppSecret.Anchor = AnchorStyles.Left | AnchorStyles.Right;

        _btnConnect = UITheme.CreatePrimaryButton("连接并登录");
        _btnConnect.Location = new Point(24, 264);
        _btnConnect.Size = new Size(140, 40);
        _btnConnect.Click += BtnConnect_Click;

        _btnSaveConfig = UITheme.CreateSecondaryButton("保存配置");
        _btnSaveConfig.Location = new Point(180, 264);
        _btnSaveConfig.Size = new Size(140, 40);
        _btnSaveConfig.Click += BtnSaveConfig_Click;

        _lblStatus = new Label
        {
            Text = "",
            Font = UITheme.SmallFont,
            ForeColor = UITheme.TextSecondary,
            AutoSize = true,
            Location = new Point(24, 324)
        };

        cardPanel.Controls.AddRange(new Control[] {
            lblTitle, lblServer, _txtServerAddress,
            lblAppId, _txtAppId, lblAppSecret, _txtAppSecret,
            _btnConnect, _btnSaveConfig, _lblStatus
        });

        Controls.Add(cardPanel);
        Controls.Add(topPanel);

        _grpcClient = new IdentityGrpcClient();
    }

    private void CenterLabelInPanel(Panel panel, Label label, int y)
    {
        panel.Layout += (s, e) =>
        {
            label.Left = (panel.Width - label.PreferredWidth) / 2;
            label.Top = y;
        };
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
