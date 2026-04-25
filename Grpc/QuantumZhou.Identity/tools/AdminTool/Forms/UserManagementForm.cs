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
        BackColor = UITheme.Background;
        AutoScaleMode = AutoScaleMode.Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Padding = new Padding(12);

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UITheme.Background
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 200F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100F));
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
            ColumnCount = 6,
            RowCount = 4,
            BackColor = Color.White
        };
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50F));
        createLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        createLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var lblCreateTitle = new Label
        {
            Text = "创建用户",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        createLayout.SetColumnSpan(lblCreateTitle, 6);
        createLayout.Controls.Add(lblCreateTitle, 0, 0);

        createLayout.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        _txtNewUsername = UITheme.CreateTextBox();
        _txtNewUsername.Dock = DockStyle.Fill;
        _txtNewUsername.Margin = new Padding(4, 6, 8, 6);
        createLayout.Controls.Add(_txtNewUsername, 1, 1);

        createLayout.Controls.Add(new Label { Text = "密码", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 1);
        _txtNewPassword = UITheme.CreateTextBox();
        _txtNewPassword.Dock = DockStyle.Fill;
        _txtNewPassword.UseSystemPasswordChar = true;
        _txtNewPassword.Margin = new Padding(4, 6, 4, 6);
        createLayout.Controls.Add(_txtNewPassword, 3, 1);

        createLayout.Controls.Add(new Label { Text = "显示名称", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        _txtNewDisplayName = UITheme.CreateTextBox();
        _txtNewDisplayName.Dock = DockStyle.Fill;
        _txtNewDisplayName.Margin = new Padding(4, 6, 8, 6);
        createLayout.Controls.Add(_txtNewDisplayName, 1, 2);

        createLayout.Controls.Add(new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 2);
        _txtNewRemark = UITheme.CreateTextBox();
        _txtNewRemark.Dock = DockStyle.Fill;
        _txtNewRemark.Margin = new Padding(4, 6, 4, 6);
        createLayout.SetColumnSpan(_txtNewRemark, 3);
        createLayout.Controls.Add(_txtNewRemark, 3, 2);

        _btnCreateUser = UITheme.CreatePrimaryButton("创建用户");
        _btnCreateUser.Size = new Size(120, 36);
        _btnCreateUser.Click += BtnCreateUser_Click;
        createLayout.SetColumnSpan(_btnCreateUser, 2);
        createLayout.Controls.Add(_btnCreateUser, 0, 3);

        cardCreate.Controls.Add(createLayout);
        mainLayout.Controls.Add(cardCreate, 0, 0);

        var cardQuery = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Margin = new Padding(0, 0, 0, 8)
        };

        var queryLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = Color.White
        };
        queryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70F));
        queryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        queryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
        queryLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        queryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        queryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        var lblQueryTitle = new Label
        {
            Text = "查询用户",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        queryLayout.SetColumnSpan(lblQueryTitle, 4);
        queryLayout.Controls.Add(lblQueryTitle, 0, 0);

        queryLayout.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        _txtQueryUsername = UITheme.CreateTextBox();
        _txtQueryUsername.Dock = DockStyle.Fill;
        _txtQueryUsername.Margin = new Padding(4, 6, 8, 6);
        queryLayout.Controls.Add(_txtQueryUsername, 1, 1);

        _btnQuery = UITheme.CreatePrimaryButton("查询");
        _btnQuery.Size = new Size(100, 32);
        _btnQuery.Click += BtnQuery_Click;
        queryLayout.Controls.Add(_btnQuery, 2, 1);

        cardQuery.Controls.Add(queryLayout);
        mainLayout.Controls.Add(cardQuery, 0, 1);

        var cardDetails = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            Padding = new Padding(16)
        };

        var detailsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 6,
            BackColor = Color.White
        };
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

        var lblDetailsTitle = new Label
        {
            Text = "用户详情",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        detailsLayout.SetColumnSpan(lblDetailsTitle, 4);
        detailsLayout.Controls.Add(lblDetailsTitle, 0, 0);

        detailsLayout.Controls.Add(new Label { Text = "用户ID", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        _lblUserId = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        detailsLayout.SetColumnSpan(_lblUserId, 3);
        detailsLayout.Controls.Add(_lblUserId, 1, 1);

        detailsLayout.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        _lblUsername = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        detailsLayout.SetColumnSpan(_lblUsername, 3);
        detailsLayout.Controls.Add(_lblUsername, 1, 2);

        detailsLayout.Controls.Add(new Label { Text = "状态", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        _pnlStatusBadge = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 4, 0, 4)
        };
        detailsLayout.SetColumnSpan(_pnlStatusBadge, 3);
        detailsLayout.Controls.Add(_pnlStatusBadge, 1, 3);

        detailsLayout.Controls.Add(new Label { Text = "创建时间", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        _lblCreatedAt = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        detailsLayout.SetColumnSpan(_lblCreatedAt, 3);
        detailsLayout.Controls.Add(_lblCreatedAt, 1, 4);

        detailsLayout.Controls.Add(new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);
        _txtRemark = UITheme.CreateTextBox();
        _txtRemark.Dock = DockStyle.Fill;
        _txtRemark.Enabled = false;
        _txtRemark.Margin = new Padding(4, 6, 8, 6);
        detailsLayout.Controls.Add(_txtRemark, 1, 5);

        _btnUpdateRemark = UITheme.CreateSecondaryButton("更新备注");
        _btnUpdateRemark.Size = new Size(100, 32);
        _btnUpdateRemark.Enabled = false;
        _btnUpdateRemark.Click += BtnUpdateRemark_Click;
        detailsLayout.Controls.Add(_btnUpdateRemark, 2, 5);

        _btnToggleStatus = new Button
        {
            Text = "启用/禁用",
            Font = UITheme.BodyFont,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(120, 36),
            Enabled = false,
            Cursor = Cursors.Hand,
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 4, 0, 4)
        };
        _btnToggleStatus.FlatAppearance.BorderSize = 0;
        _btnToggleStatus.Click += BtnToggleStatus_Click;
        detailsLayout.Controls.Add(_btnToggleStatus, 3, 5);

        cardDetails.Controls.Add(detailsLayout);
        mainLayout.Controls.Add(cardDetails, 0, 2);

        Controls.Add(mainLayout);
    }

    private void UpdateStatusBadge(bool isActive)
    {
        _pnlStatusBadge.Controls.Clear();
        var badge = isActive
            ? UITheme.CreateBadge("启用", UITheme.Success, Color.White)
            : UITheme.CreateBadge("禁用", UITheme.Error, Color.White);
        badge.Dock = DockStyle.Left;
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
        var defaultBadge = UITheme.CreateBadge("-", UITheme.TextSecondary, Color.White);
        defaultBadge.Dock = DockStyle.Left;
        _pnlStatusBadge.Controls.Add(defaultBadge);
        _lblCreatedAt.Text = "-";
        _txtRemark.Clear();
        _txtRemark.Enabled = false;
        _btnUpdateRemark.Enabled = false;
        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Text = "启用/禁用";
        _btnToggleStatus.BackColor = SystemColors.Control;
        _btnToggleStatus.ForeColor = SystemColors.ControlText;
    }
}
