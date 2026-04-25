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
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 200F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var cardCreate = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Margin = new Padding(0, 0, 0, 8)
        };

        var createLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 4,
            BackColor = Color.White
        };
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var lblCreateTitle = new Label
        {
            Text = "创建应用注册",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        createLayout.SetColumnSpan(lblCreateTitle, 4);
        createLayout.Controls.Add(lblCreateTitle, 0, 0);

        createLayout.Controls.Add(new Label { Text = "应用名称", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        _txtAppName = UITheme.CreateTextBox();
        _txtAppName.Dock = DockStyle.Fill;
        _txtAppName.Margin = new Padding(4, 6, 8, 6);
        createLayout.Controls.Add(_txtAppName, 1, 1);

        createLayout.Controls.Add(new Label { Text = "回调URL", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 1);
        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Dock = DockStyle.Fill;
        _txtCallbackUrl.Margin = new Padding(4, 6, 4, 6);
        createLayout.SetColumnSpan(_txtCallbackUrl, 2);
        createLayout.Controls.Add(_txtCallbackUrl, 3, 1);

        _btnCreate = UITheme.CreatePrimaryButton("创建应用");
        _btnCreate.Size = new Size(120, 36);
        _btnCreate.Click += BtnCreate_Click;
        createLayout.SetColumnSpan(_btnCreate, 2);
        createLayout.Controls.Add(_btnCreate, 0, 3);

        cardCreate.Controls.Add(createLayout);
        mainLayout.Controls.Add(cardCreate, 0, 0);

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
            ColumnCount = 4,
            RowCount = 5,
            BackColor = Color.White
        };
        resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        resultLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblResultTitle = new Label
        {
            Text = "创建结果（请妥善保存，AppSecret 仅显示一次）",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.Warning,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        resultLayout.SetColumnSpan(lblResultTitle, 4);
        resultLayout.Controls.Add(lblResultTitle, 0, 0);

        var lblAppId = new Label
        {
            Text = "App ID:",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        resultLayout.Controls.Add(lblAppId, 0, 1);

        var pnlAppId = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(247, 250, 252),
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(4, 4, 8, 4)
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
        resultLayout.SetColumnSpan(pnlAppId, 2);
        resultLayout.Controls.Add(pnlAppId, 1, 1);

        _btnCopyAppId = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppId.Size = new Size(80, 32);
        _btnCopyAppId.Enabled = false;
        _btnCopyAppId.Click += (s, e) => CopyToClipboard(_lblResultAppId.Text);
        resultLayout.Controls.Add(_btnCopyAppId, 3, 1);

        var lblAppSecret = new Label
        {
            Text = "App Secret:",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        resultLayout.Controls.Add(lblAppSecret, 0, 2);

        var pnlAppSecret = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(254, 252, 232),
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(4, 4, 8, 4)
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
        resultLayout.SetColumnSpan(pnlAppSecret, 2);
        resultLayout.Controls.Add(pnlAppSecret, 1, 2);

        _btnCopyAppSecret = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppSecret.Size = new Size(80, 32);
        _btnCopyAppSecret.Enabled = false;
        _btnCopyAppSecret.Click += (s, e) => CopyToClipboard(_lblResultAppSecret.Text);
        resultLayout.Controls.Add(_btnCopyAppSecret, 3, 2);

        var lblWarning = new Label
        {
            Text = "警告: AppSecret 仅在此显示一次，请务必复制保存！",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            ForeColor = UITheme.Error,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        resultLayout.SetColumnSpan(lblWarning, 4);
        resultLayout.Controls.Add(lblWarning, 0, 3);

        cardResult.Controls.Add(resultLayout);
        mainLayout.Controls.Add(cardResult, 0, 1);

        Controls.Add(mainLayout);
    }

    private async void BtnCreate_Click(object? sender, EventArgs e)
    {
        var appName = _txtAppName.Text.Trim();
        var callbackUrl = _txtCallbackUrl.Text.Trim();

        if (string.IsNullOrEmpty(appName))
        {
            UiHelper.ShowWarning("应用名称不能为空", "验证失败");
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

                UiHelper.ShowSuccess("应用注册创建成功！\n\n请务必复制保存 AppSecret，它仅显示一次！");

                _txtAppName.Clear();
                _txtCallbackUrl.Clear();
            }
            else
            {
                UiHelper.ShowError(message, "创建失败");
            }
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"操作异常: {ex.Message}");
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
        UiHelper.ShowSuccess("已复制到剪贴板");
    }

    private void ClearResult()
    {
        _lblResultAppId.Text = "-";
        _lblResultAppSecret.Text = "-";
        _btnCopyAppId.Enabled = false;
        _btnCopyAppSecret.Enabled = false;
    }
}
