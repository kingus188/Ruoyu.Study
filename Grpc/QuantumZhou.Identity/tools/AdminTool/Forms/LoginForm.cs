using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Services;
using Microsoft.Extensions.Configuration;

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
        InitializeComponent();
        LoadConfiguration();
    }

    private void InitializeComponent()
    {
        Text = "QuantumZhou Identity 管理工具 - 连接配置";
        Size = new System.Drawing.Size(500, 350);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var lblTitle = new Label
        {
            Text = "服务连接配置",
            Font = new System.Drawing.Font("Microsoft YaHei", 14, System.Drawing.FontStyle.Bold),
            Location = new System.Drawing.Point(20, 20),
            Size = new System.Drawing.Size(200, 30)
        };

        var lblServer = new Label
        {
            Text = "服务地址:",
            Location = new System.Drawing.Point(20, 70),
            Size = new System.Drawing.Size(80, 23)
        };

        _txtServerAddress = new TextBox
        {
            Location = new System.Drawing.Point(110, 67),
            Size = new System.Drawing.Size(340, 23),
            Text = "http://localhost:5001"
        };

        var lblAppId = new Label
        {
            Text = "App ID:",
            Location = new System.Drawing.Point(20, 110),
            Size = new System.Drawing.Size(80, 23)
        };

        _txtAppId = new TextBox
        {
            Location = new System.Drawing.Point(110, 107),
            Size = new System.Drawing.Size(340, 23)
        };

        var lblAppSecret = new Label
        {
            Text = "App Secret:",
            Location = new System.Drawing.Point(20, 150),
            Size = new System.Drawing.Size(80, 23)
        };

        _txtAppSecret = new TextBox
        {
            Location = new System.Drawing.Point(110, 147),
            Size = new System.Drawing.Size(340, 23),
            UseSystemPasswordChar = true
        };

        _btnConnect = new Button
        {
            Text = "连接并登录",
            Location = new System.Drawing.Point(110, 200),
            Size = new System.Drawing.Size(120, 35),
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnConnect.Click += BtnConnect_Click;

        _btnSaveConfig = new Button
        {
            Text = "保存配置",
            Location = new System.Drawing.Point(250, 200),
            Size = new System.Drawing.Size(120, 35)
        };
        _btnSaveConfig.Click += BtnSaveConfig_Click;

        _lblStatus = new Label
        {
            Text = "",
            Location = new System.Drawing.Point(20, 260),
            Size = new System.Drawing.Size(440, 40),
            ForeColor = System.Drawing.Color.Gray,
            AutoSize = false
        };

        Controls.Add(lblTitle);
        Controls.Add(lblServer);
        Controls.Add(_txtServerAddress);
        Controls.Add(lblAppId);
        Controls.Add(_txtAppId);
        Controls.Add(lblAppSecret);
        Controls.Add(_txtAppSecret);
        Controls.Add(_btnConnect);
        Controls.Add(_btnSaveConfig);
        Controls.Add(_lblStatus);

        _grpcClient = new IdentityGrpcClient();
    }

    private void LoadConfiguration()
    {
        var config = Program.Configuration;
        _txtServerAddress.Text = config["Connection:ServerAddress"] ?? "http://localhost:5001";
        _txtAppId.Text = config["AdminCredentials:AppId"] ?? "";
        _txtAppSecret.Text = config["AdminCredentials:AppSecret"] ?? "";
    }

    private async void BtnConnect_Click(object? sender, EventArgs e)
    {
        var address = _txtServerAddress.Text.Trim();
        var appId = _txtAppId.Text.Trim();
        var appSecret = _txtAppSecret.Text.Trim();

        if (string.IsNullOrEmpty(address))
        {
            ShowStatus("请输入服务地址", System.Drawing.Color.Red);
            return;
        }

        if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(appSecret))
        {
            ShowStatus("请输入 AppId 和 AppSecret", System.Drawing.Color.Red);
            return;
        }

        _btnConnect.Enabled = false;
        _btnConnect.Text = "连接中...";
        ShowStatus("正在连接服务...", System.Drawing.Color.Gray);

        try
        {
            _grpcClient.Connect(address);
            _grpcClient.AppId = appId;
            _grpcClient.AppSecret = appSecret;

            var (success, message) = await _grpcClient.TestConnectionAsync();

            if (success)
            {
                ShowStatus("连接成功！", System.Drawing.Color.Green);
                await Task.Delay(500);

                var mainForm = new MainForm(_grpcClient);
                mainForm.FormClosed += (s, args) => Close();
                Hide();
                mainForm.Show();
            }
            else
            {
                ShowStatus(message, System.Drawing.Color.Red);
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"连接异常: {ex.Message}", System.Drawing.Color.Red);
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
            var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            var config = new
            {
                Connection = new { ServerAddress = _txtServerAddress.Text.Trim() },
                AdminCredentials = new
                {
                    AppId = _txtAppId.Text.Trim(),
                    AppSecret = _txtAppSecret.Text.Trim()
                }
            };

            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
            ShowStatus("配置已保存", System.Drawing.Color.Green);
        }
        catch (Exception ex)
        {
            ShowStatus($"保存失败: {ex.Message}", System.Drawing.Color.Red);
        }
    }

    private void ShowStatus(string message, System.Drawing.Color color)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = color;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _grpcClient?.Dispose();
        base.OnFormClosing(e);
    }
}
