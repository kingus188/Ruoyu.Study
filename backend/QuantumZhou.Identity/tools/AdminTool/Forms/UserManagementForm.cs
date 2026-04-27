using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdminTool.Helpers;
using AdminTool.Services;
using QuantumZhou.Identity.Contract.Protos;

namespace AdminTool.Forms;

public class UserManagementForm : Form
{
    private readonly IdentityGrpcClient _grpcClient;

    private TextBox _txtNewUsername = null!;
    private TextBox _txtNewPassword = null!;
    private TextBox _txtNewDisplayName = null!;
    private TextBox _txtNewRemark = null!;
    private Button _btnCreateUser = null!;

    private TextBox _txtQueryUsername = null!;
    private Button _btnQuery = null!;

    private TextBox _txtQueryPhone = null!;
    private Button _btnQueryByPhone = null!;

    private Label _lblUserId = null!;
    private Label _lblUsername = null!;
    private Panel _pnlStatusBadge = null!;
    private Label _lblCreatedAt = null!;
    private TextBox _txtRemark = null!;
    private Button _btnUpdateRemark = null!;
    private Button _btnToggleStatus = null!;

    private UserDetailInfo? _currentUser;

    public UserManagementForm(IdentityGrpcClient grpcClient)
    {
        _grpcClient = grpcClient;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "用户管理";
        Size = UITheme.Scale(new Size(760, 700));
        MinimumSize = UITheme.Scale(new Size(600, 580));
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
            RowCount = 4,
            Padding = new Padding(0)
        };
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(48F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(200F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(196F)));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var headerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.Background
        };
        var lblHeader = new Label
        {
            Text = "👤 用户管理",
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
            RowCount = 4,
            BackColor = UITheme.CardBackground
        };
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(80F)));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(80F)));
        createInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));
        createInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));

        var lblCreateTitle = UiHelper.CreateFormTitle("创建用户");
        createInner.SetColumnSpan(lblCreateTitle, 4);
        createInner.Controls.Add(lblCreateTitle, 0, 0);

        var lblUsername = new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblUsername, 0, 1);

        _txtNewUsername = UITheme.CreateTextBox();
        _txtNewUsername.Dock = DockStyle.Fill;
        _txtNewUsername.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        createInner.Controls.Add(_txtNewUsername, 1, 1);

        var lblPassword = new Label { Text = "密码", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblPassword, 2, 1);

        _txtNewPassword = UITheme.CreateTextBox();
        _txtNewPassword.UseSystemPasswordChar = true;
        _txtNewPassword.Dock = DockStyle.Fill;
        _txtNewPassword.Margin = new Padding(0, UITheme.Scale(4), 0, UITheme.Scale(4));
        createInner.Controls.Add(_txtNewPassword, 3, 1);

        var lblDisplayName = new Label { Text = "显示名称", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblDisplayName, 0, 2);

        _txtNewDisplayName = UITheme.CreateTextBox();
        _txtNewDisplayName.Dock = DockStyle.Fill;
        _txtNewDisplayName.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        createInner.Controls.Add(_txtNewDisplayName, 1, 2);

        var lblRemark = new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        createInner.Controls.Add(lblRemark, 2, 2);

        _txtNewRemark = UITheme.CreateTextBox();
        _txtNewRemark.Dock = DockStyle.Fill;
        _txtNewRemark.Margin = new Padding(0, UITheme.Scale(4), 0, UITheme.Scale(4));
        createInner.Controls.Add(_txtNewRemark, 3, 2);

        _btnCreateUser = UITheme.CreatePrimaryButton("创建用户");
        _btnCreateUser.Dock = DockStyle.Left;
        _btnCreateUser.Size = UITheme.Scale(new Size(140, 40));
        _btnCreateUser.Click += BtnCreateUser_Click;
        createInner.Controls.Add(_btnCreateUser, 0, 3);
        createInner.SetColumnSpan(_btnCreateUser, 2);

        cardCreate.Controls.Add(createInner);
        rootPanel.Controls.Add(cardCreate, 0, 1);

        var cardQuery = UITheme.CreateModernCard();
        cardQuery.Dock = DockStyle.Fill;
        cardQuery.Padding = UITheme.Scale(new Padding(20));
        cardQuery.Margin = new Padding(0, UITheme.Scale(12), 0, 0);

        var queryInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = UITheme.CardBackground
        };
        queryInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(80F)));
        queryInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        queryInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(140F)));
        queryInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        queryInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));
        queryInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));

        var lblQueryTitle = UiHelper.CreateFormTitle("查询用户");
        queryInner.SetColumnSpan(lblQueryTitle, 3);
        queryInner.Controls.Add(lblQueryTitle, 0, 0);

        var lblQueryUsername = new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        queryInner.Controls.Add(lblQueryUsername, 0, 1);

        _txtQueryUsername = UITheme.CreateTextBox();
        _txtQueryUsername.Dock = DockStyle.Fill;
        _txtQueryUsername.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        queryInner.Controls.Add(_txtQueryUsername, 1, 1);

        _btnQuery = UITheme.CreatePrimaryButton("查询");
        _btnQuery.Dock = DockStyle.Fill;
        _btnQuery.Click += BtnQuery_Click;
        queryInner.Controls.Add(_btnQuery, 2, 1);

        var lblQueryPhone = new Label { Text = "手机号", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        queryInner.Controls.Add(lblQueryPhone, 0, 2);

        _txtQueryPhone = UITheme.CreateTextBox();
        _txtQueryPhone.Dock = DockStyle.Fill;
        _txtQueryPhone.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        queryInner.Controls.Add(_txtQueryPhone, 1, 2);

        _btnQueryByPhone = UITheme.CreatePrimaryButton("查询");
        _btnQueryByPhone.Dock = DockStyle.Fill;
        _btnQueryByPhone.Click += BtnQueryByPhone_Click;
        queryInner.Controls.Add(_btnQueryByPhone, 2, 2);

        cardQuery.Controls.Add(queryInner);
        rootPanel.Controls.Add(cardQuery, 0, 2);

        var cardDetails = UITheme.CreateModernCard();
        cardDetails.Dock = DockStyle.Fill;
        cardDetails.Padding = UITheme.Scale(new Padding(20));
        cardDetails.Margin = new Padding(0, UITheme.Scale(12), 0, 0);

        var detailsInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 6,
            BackColor = UITheme.CardBackground
        };
        detailsInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(100F)));
        detailsInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        detailsInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(140F)));
        detailsInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UITheme.Scale(140F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(32F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(44F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(44F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(44F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(44F)));
        detailsInner.RowStyles.Add(new RowStyle(SizeType.Absolute, UITheme.Scale(56F)));

        var lblDetailsTitle = UiHelper.CreateFormTitle("用户详情");
        detailsInner.SetColumnSpan(lblDetailsTitle, 4);
        detailsInner.Controls.Add(lblDetailsTitle, 0, 0);

        var lblUserId = new Label { Text = "用户ID", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(lblUserId, 0, 1);

        _lblUserId = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(_lblUserId, 1, 1);

        var lblUsernameVal = new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(lblUsernameVal, 0, 2);

        _lblUsername = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(_lblUsername, 1, 2);

        var lblStatus = new Label { Text = "状态", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(lblStatus, 0, 3);

        _pnlStatusBadge = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = new Padding(0, UITheme.Scale(4), 0, UITheme.Scale(4))
        };
        detailsInner.Controls.Add(_pnlStatusBadge, 1, 3);

        var lblCreatedAt = new Label { Text = "创建时间", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(lblCreatedAt, 0, 4);

        _lblCreatedAt = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(_lblCreatedAt, 1, 4);

        var lblRemarkVal = new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, UITheme.Scale(8), 0, 0) };
        detailsInner.Controls.Add(lblRemarkVal, 0, 5);

        _txtRemark = UITheme.CreateTextBox();
        _txtRemark.Dock = DockStyle.Fill;
        _txtRemark.Enabled = false;
        _txtRemark.Margin = new Padding(0, UITheme.Scale(4), UITheme.Scale(8), UITheme.Scale(4));
        detailsInner.Controls.Add(_txtRemark, 1, 5);

        _btnUpdateRemark = UITheme.CreateSecondaryButton("更新备注");
        _btnUpdateRemark.Dock = DockStyle.Fill;
        _btnUpdateRemark.Enabled = false;
        _btnUpdateRemark.Click += BtnUpdateRemark_Click;
        detailsInner.Controls.Add(_btnUpdateRemark, 2, 5);

        _btnToggleStatus = UITheme.CreateDangerButton("启用/禁用");
        _btnToggleStatus.Dock = DockStyle.Fill;
        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Click += BtnToggleStatus_Click;
        detailsInner.Controls.Add(_btnToggleStatus, 3, 5);

        cardDetails.Controls.Add(detailsInner);
        rootPanel.Controls.Add(cardDetails, 0, 3);

        Controls.Add(rootPanel);
    }

    private void UpdateStatusBadge(bool isActive)
    {
        _pnlStatusBadge.Controls.Clear();
        var badge = isActive
            ? UITheme.CreateBadge("✓ 启用", UITheme.Success, Color.White)
            : UITheme.CreateBadge("✕ 禁用", UITheme.Error, Color.White);
        badge.Dock = DockStyle.Left;
        badge.Margin = new Padding(0, UITheme.Scale(6), 0, UITheme.Scale(6));
        _pnlStatusBadge.Controls.Add(badge);
    }

    private async void BtnCreateUser_Click(object? sender, EventArgs e)
    {
        var username = _txtNewUsername.Text.Trim();
        var password = _txtNewPassword.Text;
        var displayName = _txtNewDisplayName.Text.Trim();
        var remark = _txtNewRemark.Text.Trim();

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            UiHelper.ShowWarning("用户名和密码不能为空", "验证失败");
            return;
        }

        _btnCreateUser.Enabled = false;
        _btnCreateUser.Text = "创建中...";

        try
        {
            var (success, message, userId, createdUsername) = await _grpcClient.CreatePasswordUserAsync(username, password, displayName, remark);

            if (success)
            {
                UiHelper.ShowSuccess($"用户创建成功！\n用户ID: {userId}\n用户名: {createdUsername}");
                _txtNewUsername.Clear();
                _txtNewPassword.Clear();
                _txtNewDisplayName.Clear();
                _txtNewRemark.Clear();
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
            _btnCreateUser.Enabled = true;
            _btnCreateUser.Text = "创建用户";
        }
    }

    private async void BtnQuery_Click(object? sender, EventArgs e)
    {
        var username = _txtQueryUsername.Text.Trim();
        if (string.IsNullOrEmpty(username))
        {
            UiHelper.ShowWarning("请输入用户名");
            return;
        }

        _btnQuery.Enabled = false;
        _btnQuery.Text = "查询中...";

        try
        {
            var (success, message, user) = await _grpcClient.GetUserByUsernameAsync(username);

            if (success && user != null)
            {
                _currentUser = user;
                _lblUserId.Text = user.UserId;
                _lblUsername.Text = user.Username;
                UpdateStatusBadge(user.IsActive);
                _lblCreatedAt.Text = DateTimeOffset.FromUnixTimeSeconds(user.CreatedAt).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                _txtRemark.Text = user.Remark;
                _txtRemark.Enabled = true;
                _btnUpdateRemark.Enabled = true;
                _btnToggleStatus.Enabled = true;
                _btnToggleStatus.Text = user.IsActive ? "禁用用户" : "启用用户";
                _btnToggleStatus.BackColor = user.IsActive ? UITheme.Error : UITheme.Success;
                _btnToggleStatus.ForeColor = Color.White;
            }
            else
            {
                ClearUserDetails();
                UiHelper.ShowWarning(message, "未找到");
            }
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"查询异常: {ex.Message}");
        }
        finally
        {
            _btnQuery.Enabled = true;
            _btnQuery.Text = "查询";
        }
    }

    private async void BtnQueryByPhone_Click(object? sender, EventArgs e)
    {
        var phone = _txtQueryPhone.Text.Trim();
        if (string.IsNullOrEmpty(phone))
        {
            UiHelper.ShowWarning("请输入手机号");
            return;
        }

        _btnQueryByPhone.Enabled = false;
        _btnQueryByPhone.Text = "查询中...";

        try
        {
            var (success, message, user) = await _grpcClient.GetUserByPhoneAsync(phone);

            if (success && user != null)
            {
                _currentUser = user;
                _lblUserId.Text = user.UserId;
                _lblUsername.Text = user.Username;
                UpdateStatusBadge(user.IsActive);
                _lblCreatedAt.Text = DateTimeOffset.FromUnixTimeSeconds(user.CreatedAt).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                _txtRemark.Text = user.Remark;
                _txtRemark.Enabled = true;
                _btnUpdateRemark.Enabled = true;
                _btnToggleStatus.Enabled = true;
                _btnToggleStatus.Text = user.IsActive ? "禁用用户" : "启用用户";
                _btnToggleStatus.BackColor = user.IsActive ? UITheme.Error : UITheme.Success;
                _btnToggleStatus.ForeColor = Color.White;
            }
            else
            {
                ClearUserDetails();
                UiHelper.ShowWarning(message, "未找到");
            }
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"查询异常: {ex.Message}");
        }
        finally
        {
            _btnQueryByPhone.Enabled = true;
            _btnQueryByPhone.Text = "查询";
        }
    }

    private async void BtnUpdateRemark_Click(object? sender, EventArgs e)
    {
        if (_currentUser == null) return;

        var remark = _txtRemark.Text.Trim();

        _btnUpdateRemark.Enabled = false;
        _btnUpdateRemark.Text = "更新中...";

        try
        {
            var (success, message) = await _grpcClient.UpdateUserRemarkAsync(_currentUser.UserId, remark);

            if (success)
            {
                UiHelper.ShowSuccess("备注更新成功");
                _currentUser.Remark = remark;
            }
            else
            {
                UiHelper.ShowError(message, "更新失败");
            }
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"更新异常: {ex.Message}");
        }
        finally
        {
            _btnUpdateRemark.Enabled = true;
            _btnUpdateRemark.Text = "更新备注";
        }
    }

    private async void BtnToggleStatus_Click(object? sender, EventArgs e)
    {
        if (_currentUser == null) return;

        var newStatus = !_currentUser.IsActive;
        var actionText = newStatus ? "启用" : "禁用";

        if (MessageBox.Show($"确定要{actionText}用户 \"{_currentUser.Username}\" 吗？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Text = "处理中...";

        try
        {
            var (success, message) = await _grpcClient.SetUserActiveStatusAsync(_currentUser.UserId, newStatus);

            if (success)
            {
                UiHelper.ShowSuccess($"用户已{actionText}");
                _currentUser.IsActive = newStatus;
                UpdateStatusBadge(newStatus);
                _btnToggleStatus.Text = newStatus ? "禁用用户" : "启用用户";
                _btnToggleStatus.BackColor = newStatus ? UITheme.Error : UITheme.Success;
            }
            else
            {
                UiHelper.ShowError(message, "操作失败");
            }
        }
        catch (Exception ex)
        {
            UiHelper.ShowError($"操作异常: {ex.Message}");
        }
        finally
        {
            _btnToggleStatus.Enabled = true;
        }
    }

    private void ClearUserDetails()
    {
        _currentUser = null;
        _lblUserId.Text = "-";
        _lblUsername.Text = "-";
        _pnlStatusBadge.Controls.Clear();
        var defaultBadge = UITheme.CreateBadge("-", UITheme.TextMuted, Color.White);
        defaultBadge.Dock = DockStyle.Left;
        defaultBadge.Margin = new Padding(0, UITheme.Scale(6), 0, UITheme.Scale(6));
        _pnlStatusBadge.Controls.Add(defaultBadge);
        _lblCreatedAt.Text = "-";
        _txtRemark.Clear();
        _txtRemark.Enabled = false;
        _btnUpdateRemark.Enabled = false;
        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Text = "启用/禁用";
        _btnToggleStatus.BackColor = UITheme.Error;
        _btnToggleStatus.ForeColor = Color.White;
    }
}
