using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;

namespace AdminTool.Forms;

public class AppRegistrationForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;

    private TextBox _txtAppName = null!;
    private TextBox _txtCallbackUrl = null!;
    private Button _btnCreate = null!;

    private Label _lblResultAppId = null!;
    private Label _lblResultAppSecret = null!;
    private Button _btnCopyAppId = null!;
    private Button _btnCopyAppSecret = null!;

    public AppRegistrationForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "应用注册管理";
        Size = new Size(860, 540);
        BackColor = UITheme.Background;

        var cardCreate = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 12),
            Size = new Size(820, 160)
        };

        var lblCreateTitle = new Label
        {
            Text = "创建应用注册",
            Font = UITheme.SubTitleFont,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardCreate.Controls.Add(lblCreateTitle);

        cardCreate.Controls.Add(new Label { Text = "应用名称", Location = new Point(16, 48), AutoSize = true });
        _txtAppName = UITheme.CreateTextBox();
        _txtAppName.Location = new Point(100, 45);
        _txtAppName.Size = new Size(300, 28);
        cardCreate.Controls.Add(_txtAppName);

        cardCreate.Controls.Add(new Label { Text = "回调URL", Location = new Point(16, 88), AutoSize = true });
        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Location = new Point(100, 85);
        _txtCallbackUrl.Size = new Size(500, 28);
        cardCreate.Controls.Add(_txtCallbackUrl);

        _btnCreate = UITheme.CreatePrimaryButton("创建应用");
        _btnCreate.Location = new Point(100, 115);
        _btnCreate.Size = new Size(120, 36);
        _btnCreate.Click += BtnCreate_Click;
        cardCreate.Controls.Add(_btnCreate);

        Controls.Add(cardCreate);

        var cardResult = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 190),
            Size = new Size(820, 260)
        };

        var lblResultTitle = new Label
        {
            Text = "创建结果（请妥善保存，AppSecret 仅显示一次）",
            Font = UITheme.SubTitleFont,
            Location = new Point(16, 12),
            ForeColor = UITheme.Warning,
            AutoSize = true
        };
        cardResult.Controls.Add(lblResultTitle);

        var lblAppId = new Label
        {
            Text = "App ID:",
            Location = new Point(16, 50),
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            AutoSize = true
        };
        cardResult.Controls.Add(lblAppId);

        var pnlAppId = new Panel
        {
            Location = new Point(100, 47),
            Size = new Size(520, 28),
            BackColor = Color.FromArgb(247, 250, 252),
            BorderStyle = BorderStyle.FixedSingle
        };
        _lblResultAppId = new Label
        {
            Text = "-",
            Font = UITheme.MonoFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            Padding = new Padding(4, 4, 0, 0)
        };
        pnlAppId.Controls.Add(_lblResultAppId);
        cardResult.Controls.Add(pnlAppId);

        _btnCopyAppId = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppId.Location = new Point(640, 45);
        _btnCopyAppId.Size = new Size(80, 32);
        _btnCopyAppId.Enabled = false;
        _btnCopyAppId.Click += (s, e) => CopyToClipboard(_lblResultAppId.Text);
        cardResult.Controls.Add(_btnCopyAppId);

        var lblAppSecret = new Label
        {
            Text = "App Secret:",
            Location = new Point(16, 95),
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            AutoSize = true
        };
        cardResult.Controls.Add(lblAppSecret);

        var pnlAppSecret = new Panel
        {
            Location = new Point(100, 92),
            Size = new Size(520, 28),
            BackColor = Color.FromArgb(254, 252, 232),
            BorderStyle = BorderStyle.FixedSingle
        };
        _lblResultAppSecret = new Label
        {
            Text = "-",
            Font = UITheme.MonoFont,
            ForeColor = UITheme.Error,
            Dock = DockStyle.Fill,
            Padding = new Padding(4, 4, 0, 0)
        };
        pnlAppSecret.Controls.Add(_lblResultAppSecret);
        cardResult.Controls.Add(pnlAppSecret);

        _btnCopyAppSecret = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppSecret.Location = new Point(640, 90);
        _btnCopyAppSecret.Size = new Size(80, 32);
        _btnCopyAppSecret.Enabled = false;
        _btnCopyAppSecret.Click += (s, e) => CopyToClipboard(_lblResultAppSecret.Text);
        cardResult.Controls.Add(_btnCopyAppSecret);

        var lblWarning = new Label
        {
            Text = "警告: AppSecret 仅在此显示一次，请务必复制保存！",
            Location = new Point(16, 145),
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            ForeColor = UITheme.Error,
            AutoSize = true
        };
        cardResult.Controls.Add(lblWarning);

        Controls.Add(cardResult);
    }

    private async void BtnCreate_Click(object? sender, EventArgs e)
    {
        var appName = _txtAppName.Text.Trim();
        var callbackUrl = _txtCallbackUrl.Text.Trim();

        if (string.IsNullOrEmpty(appName))
        {
            MessageBox.Show("应用名称不能为空", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnCreate.Enabled = false;
        _btnCreate.Text = "创建中...";
        ClearResult();

        try
        {
            var (success, message, newAppId, newAppSecret) = await _grpcClient.CreateAppRegistrationAsync(appName, callbackUrl);

            if (success)
            {
                _lblResultAppId.Text = newAppId ?? "-";
                _lblResultAppSecret.Text = newAppSecret ?? "-";
                _btnCopyAppId.Enabled = true;
                _btnCopyAppSecret.Enabled = true;

                MessageBox.Show("应用注册创建成功！\n\n请务必复制保存 AppSecret，它仅显示一次！", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);

                _txtAppName.Clear();
                _txtCallbackUrl.Clear();
            }
            else
            {
                MessageBox.Show(message, "创建失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"操作异常: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnCreate.Enabled = true;
            _btnCreate.Text = "创建应用";
        }
    }

    private void CopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text) || text == "-") return;
        Clipboard.SetText(text);
        MessageBox.Show("已复制到剪贴板", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ClearResult()
    {
        _lblResultAppId.Text = "-";
        _lblResultAppSecret.Text = "-";
        _btnCopyAppId.Enabled = false;
        _btnCopyAppSecret.Enabled = false;
    }
}
