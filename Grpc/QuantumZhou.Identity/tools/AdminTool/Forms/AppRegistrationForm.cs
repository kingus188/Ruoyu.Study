using System;
using System.Threading.Tasks;
using System.Windows.Forms;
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
        Size = new System.Drawing.Size(820, 500);

        var grpCreate = new GroupBox
        {
            Text = "创建应用注册",
            Location = new System.Drawing.Point(20, 20),
            Size = new System.Drawing.Size(760, 160)
        };

        grpCreate.Controls.Add(new Label { Text = "应用名称:", Location = new System.Drawing.Point(20, 35), Size = new System.Drawing.Size(80, 23) });
        _txtAppName = new TextBox { Location = new System.Drawing.Point(100, 32), Size = new System.Drawing.Size(300, 23) };
        grpCreate.Controls.Add(_txtAppName);

        grpCreate.Controls.Add(new Label { Text = "回调URL:", Location = new System.Drawing.Point(20, 75), Size = new System.Drawing.Size(80, 23) });
        _txtCallbackUrl = new TextBox { Location = new System.Drawing.Point(100, 72), Size = new System.Drawing.Size(500, 23) };
        grpCreate.Controls.Add(_txtCallbackUrl);

        _btnCreate = new Button
        {
            Text = "创建应用",
            Location = new System.Drawing.Point(100, 110),
            Size = new System.Drawing.Size(120, 35),
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnCreate.Click += BtnCreate_Click;
        grpCreate.Controls.Add(_btnCreate);

        Controls.Add(grpCreate);

        var grpResult = new GroupBox
        {
            Text = "创建结果（请妥善保存，AppSecret 仅显示一次）",
            Location = new System.Drawing.Point(20, 200),
            Size = new System.Drawing.Size(760, 200)
        };

        grpResult.Controls.Add(new Label { Text = "App ID:", Location = new System.Drawing.Point(20, 40), Size = new System.Drawing.Size(80, 23), Font = new System.Drawing.Font("Microsoft YaHei", 9, System.Drawing.FontStyle.Bold) });
        _lblResultAppId = new Label { Text = "-", Location = new System.Drawing.Point(100, 40), Size = new System.Drawing.Size(500, 23), AutoSize = false };
        grpResult.Controls.Add(_lblResultAppId);

        _btnCopyAppId = new Button
        {
            Text = "复制",
            Location = new System.Drawing.Point(620, 37),
            Size = new System.Drawing.Size(80, 28),
            Enabled = false
        };
        _btnCopyAppId.Click += (s, e) => CopyToClipboard(_lblResultAppId.Text);
        grpResult.Controls.Add(_btnCopyAppId);

        grpResult.Controls.Add(new Label { Text = "App Secret:", Location = new System.Drawing.Point(20, 85), Size = new System.Drawing.Size(80, 23), Font = new System.Drawing.Font("Microsoft YaHei", 9, System.Drawing.FontStyle.Bold) });
        _lblResultAppSecret = new Label { Text = "-", Location = new System.Drawing.Point(100, 85), Size = new System.Drawing.Size(500, 23), AutoSize = false, ForeColor = System.Drawing.Color.Red };
        grpResult.Controls.Add(_lblResultAppSecret);

        _btnCopyAppSecret = new Button
        {
            Text = "复制",
            Location = new System.Drawing.Point(620, 82),
            Size = new System.Drawing.Size(80, 28),
            Enabled = false
        };
        _btnCopyAppSecret.Click += (s, e) => CopyToClipboard(_lblResultAppSecret.Text);
        grpResult.Controls.Add(_btnCopyAppSecret);

        var lblWarning = new Label
        {
            Text = "警告: AppSecret 仅在此显示一次，请务必复制保存！",
            Location = new System.Drawing.Point(20, 130),
            Size = new System.Drawing.Size(500, 23),
            ForeColor = System.Drawing.Color.Red,
            Font = new System.Drawing.Font("Microsoft YaHei", 9, System.Drawing.FontStyle.Bold)
        };
        grpResult.Controls.Add(lblWarning);

        Controls.Add(grpResult);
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
