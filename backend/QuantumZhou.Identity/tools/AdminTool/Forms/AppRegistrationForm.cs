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
        Size = UITheme.Scale(new Size(720, 560));
        MinimumSize = UITheme.Scale(new Size(560, 440));
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        MaximizeBox = true;
        FormBorderStyle = FormBorderStyle.Sizable;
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
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(180F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };
        var lblHeader = new Label
        {
            Text = "📱 应用注册",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft
        };
        headerPanel.Controls.Add(lblHeader);
        rootPanel.Controls.Add(headerPanel, 0, 0);

        var cardCreate = UITheme.CreateModernCard();
        cardCreate.Dock = DockStyle.Fill;
        cardCreate.Padding = UITheme.Scale(new Padding(20));

        var createInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 3,
            BackColor = UITheme.CardBackground
        };
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(80F)));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(80F)));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(36F)));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));

        var lblCreateTitle = UiHelper.CreateFormTitle("创建应用注册");
        createInner.SetColumnSpan(lblCreateTitle, 4);
        createInner.Controls.Add(lblCreateTitle, 0, 0);

        var lblAppName = new Label { Text = "应用名称", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblAppName, 0, 1);

        _txtAppName = UITheme.CreateTextBox();
        _txtAppName.Dock = DockStyle.Fill;
        _txtAppName.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        createInner.Controls.Add(_txtAppName, 1, 1);

        var lblCallbackUrl = new Label { Text = "回调URL", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblCallbackUrl, 2, 1);

        _txtCallbackUrl = UITheme.CreateTextBox();
        _txtCallbackUrl.Dock = DockStyle.Fill;
        _txtCallbackUrl.Margin = new Padding(0, UITheme.Scale(4), 0, UITheme.Scale(4));
        createInner.Controls.Add(_txtCallbackUrl, 3, 1);

        _btnCreate = UITheme.CreatePrimaryButton("创建应用");
        _btnCreate.Dock = DockStyle.Left;
        _btnCreate.Size = UITheme.Scale(new Size(140, 40));
        _btnCreate.Click += BtnCreate_Click;
        createInner.Controls.Add(_btnCreate, 0, 2);
        createInner.SetColumnSpan(_btnCreate, 2);

        cardCreate.Controls.Add(createInner);
        rootPanel.Controls.Add(cardCreate, 0, 1);

        var cardResult = UITheme.CreateModernCard();
        cardResult.Dock = DockStyle.Fill;
        cardResult.Padding = UITheme.Scale(new Padding(20));
        cardResult.Margin = new Padding(0, UITheme.Scale(12), 0, 0);

        var resultInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            BackColor = UITheme.CardBackground
        };
        resultInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(100F)));
        resultInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        resultInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(100F)));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(36F)));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(40F)));
        resultInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblResultTitle = new Label
        {
            Text = "创建结果（请妥善保存，AppSecret 仅显示一次）",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.Warning,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        resultInner.SetColumnSpan(lblResultTitle, 3);
        resultInner.Controls.Add(lblResultTitle, 0, 0);

        var lblAppId = new Label
        {
            Text = "App ID:",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        resultInner.Controls.Add(lblAppId, 0, 1);

        var pnlAppId = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.AccentLight,
            BorderStyle = BorderStyle.None,
            Padding = UITheme.Scale(new Padding(8, 8, 8, 8)),
            Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4))
        };
        UITheme.SetRoundedRegion(pnlAppId, UITheme.Scale(8));
        _lblResultAppId = new Label
        {
            Text = "-",
            Font = UITheme.MonoFont,
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        pnlAppId.Controls.Add(_lblResultAppId);
        resultInner.Controls.Add(pnlAppId, 1, 1);

        _btnCopyAppId = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppId.Dock = DockStyle.Fill;
        _btnCopyAppId.Enabled = false;
        _btnCopyAppId.Click += (s, e) => CopyToClipboard(_lblResultAppId.Text);
        resultInner.Controls.Add(_btnCopyAppId, 2, 1);

        var lblAppSecret = new Label
        {
            Text = "App Secret:",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            ForeColor = UITheme.TextPrimary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        resultInner.Controls.Add(lblAppSecret, 0, 2);

        var pnlAppSecret = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.WarningLight,
            BorderStyle = BorderStyle.None,
            Padding = UITheme.Scale(new Padding(8, 8, 8, 8)),
            Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4))
        };
        UITheme.SetRoundedRegion(pnlAppSecret, UITheme.Scale(8));
        _lblResultAppSecret = new Label
        {
            Text = "-",
            Font = UITheme.MonoFont,
            ForeColor = UITheme.Error,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        pnlAppSecret.Controls.Add(_lblResultAppSecret);
        resultInner.Controls.Add(pnlAppSecret, 1, 2);

        _btnCopyAppSecret = UITheme.CreateSecondaryButton("复制");
        _btnCopyAppSecret.Dock = DockStyle.Fill;
        _btnCopyAppSecret.Enabled = false;
        _btnCopyAppSecret.Click += (s, e) => CopyToClipboard(_lblResultAppSecret.Text);
        resultInner.Controls.Add(_btnCopyAppSecret, 2, 2);

        var lblWarning = new Label
        {
            Text = "⚠️ 警告: AppSecret 仅在此显示一次，请务必复制保存！",
            Font = new Font(UITheme.LabelFont, FontStyle.Bold),
            ForeColor = UITheme.Error,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, UITheme.Scale(8), 0, 0)
        };
        resultInner.SetColumnSpan(lblWarning, 3);
        resultInner.Controls.Add(lblWarning, 0, 3);

        cardResult.Controls.Add(resultInner);
        rootPanel.Controls.Add(cardResult, 0, 2);

        Controls.Add(rootPanel);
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
