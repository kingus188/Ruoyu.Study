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
        Size = new Size(860, 620);
        BackColor = UITheme.Background;

        // Card 1: 创建用户
        var cardCreate = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 12),
            Size = new Size(820, 170)
        };

        var lblCreateTitle = new Label
        {
            Text = "创建用户",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardCreate.Controls.Add(lblCreateTitle);

        cardCreate.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(16, 48), AutoSize = true });
        _txtNewUsername = UITheme.CreateTextBox();
        _txtNewUsername.Location = new Point(80, 45);
        _txtNewUsername.Size = new Size(180, 28);
        cardCreate.Controls.Add(_txtNewUsername);

        cardCreate.Controls.Add(new Label { Text = "密码", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(280, 48), AutoSize = true });
        _txtNewPassword = UITheme.CreateTextBox();
        _txtNewPassword.Location = new Point(340, 45);
        _txtNewPassword.Size = new Size(180, 28);
        _txtNewPassword.UseSystemPasswordChar = true;
        cardCreate.Controls.Add(_txtNewPassword);

        cardCreate.Controls.Add(new Label { Text = "显示名称", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(16, 88), AutoSize = true });
        _txtNewDisplayName = UITheme.CreateTextBox();
        _txtNewDisplayName.Location = new Point(80, 85);
        _txtNewDisplayName.Size = new Size(180, 28);
        cardCreate.Controls.Add(_txtNewDisplayName);

        cardCreate.Controls.Add(new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(280, 88), AutoSize = true });
        _txtNewRemark = UITheme.CreateTextBox();
        _txtNewRemark.Location = new Point(340, 85);
        _txtNewRemark.Size = new Size(460, 28);
        cardCreate.Controls.Add(_txtNewRemark);

        _btnCreateUser = UITheme.CreatePrimaryButton("创建用户");
        _btnCreateUser.Location = new Point(80, 125);
        _btnCreateUser.Size = new Size(120, 36);
        _btnCreateUser.Click += BtnCreateUser_Click;
        cardCreate.Controls.Add(_btnCreateUser);

        Controls.Add(cardCreate);

        // Card 2: 查询用户
        var cardQuery = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 200),
            Size = new Size(820, 80)
        };

        var lblQueryTitle = new Label
        {
            Text = "查询用户",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 8),
            AutoSize = true
        };
        cardQuery.Controls.Add(lblQueryTitle);

        cardQuery.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(16, 40), AutoSize = true });
        _txtQueryUsername = UITheme.CreateTextBox();
        _txtQueryUsername.Location = new Point(80, 37);
        _txtQueryUsername.Size = new Size(250, 28);
        cardQuery.Controls.Add(_txtQueryUsername);

        _btnQuery = UITheme.CreatePrimaryButton("查询");
        _btnQuery.Location = new Point(350, 35);
        _btnQuery.Size = new Size(100, 32);
        _btnQuery.Click += BtnQuery_Click;
        cardQuery.Controls.Add(_btnQuery);

        Controls.Add(cardQuery);

        // Card 3: 用户详情
        var cardDetails = new Panel
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(12, 300),
            Size = new Size(820, 270)
        };

        var lblDetailsTitle = new Label
        {
            Text = "用户详情",
            Font = UITheme.SubTitleFont,
            ForeColor = UITheme.TextPrimary,
            Location = new Point(16, 12),
            AutoSize = true
        };
        cardDetails.Controls.Add(lblDetailsTitle);

        int y = 52;
        int labelX = 16;
        int valueX = 100;
        int rowHeight = 36;

        cardDetails.Controls.Add(new Label { Text = "用户ID", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(labelX, y), AutoSize = true });
        _lblUserId = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Location = new Point(valueX, y), Size = new Size(400, 24), AutoSize = false };
        cardDetails.Controls.Add(_lblUserId);
        y += rowHeight;

        cardDetails.Controls.Add(new Label { Text = "用户名", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(labelX, y), AutoSize = true });
        _lblUsername = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Location = new Point(valueX, y), Size = new Size(200, 24), AutoSize = false };
        cardDetails.Controls.Add(_lblUsername);
        y += rowHeight;

        cardDetails.Controls.Add(new Label { Text = "状态", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(labelX, y), AutoSize = true });
        _pnlStatusBadge = new Panel
        {
            Location = new Point(valueX, y),
            Size = new Size(100, 24),
            BackColor = Color.Transparent
        };
        cardDetails.Controls.Add(_pnlStatusBadge);
        y += rowHeight;

        cardDetails.Controls.Add(new Label { Text = "创建时间", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(labelX, y), AutoSize = true });
        _lblCreatedAt = new Label { Text = "-", Font = UITheme.BodyFont, ForeColor = UITheme.TextPrimary, Location = new Point(valueX, y), Size = new Size(300, 24), AutoSize = false };
        cardDetails.Controls.Add(_lblCreatedAt);
        y += rowHeight;

        cardDetails.Controls.Add(new Label { Text = "备注", Font = UITheme.LabelFont, ForeColor = UITheme.TextSecondary, Location = new Point(labelX, y), AutoSize = true });
        _txtRemark = UITheme.CreateTextBox();
        _txtRemark.Location = new Point(valueX, y);
        _txtRemark.Size = new Size(450, 28);
        _txtRemark.Enabled = false;
        cardDetails.Controls.Add(_txtRemark);

        _btnUpdateRemark = UITheme.CreateSecondaryButton("更新备注");
        _btnUpdateRemark.Location = new Point(560, y - 2);
        _btnUpdateRemark.Size = new Size(100, 32);
        _btnUpdateRemark.Enabled = false;
        _btnUpdateRemark.Click += BtnUpdateRemark_Click;
        cardDetails.Controls.Add(_btnUpdateRemark);
        y += rowHeight + 8;

        _btnToggleStatus = new Button
        {
            Text = "启用/禁用",
            Font = UITheme.BodyFont,
            FlatStyle = FlatStyle.Flat,
            Size = new Size(120, 36),
            Location = new Point(valueX, y),
            Enabled = false,
            Cursor = Cursors.Hand
        };
        _btnToggleStatus.FlatAppearance.BorderSize = 0;
        _btnToggleStatus.Click += BtnToggleStatus_Click;
        cardDetails.Controls.Add(_btnToggleStatus);

        Controls.Add(cardDetails);
    }

    private void UpdateStatusBadge(bool isActive)
    {
        _pnlStatusBadge.Controls.Clear();
        var badge = isActive
            ? UITheme.CreateBadge("启用", UITheme.Success, Color.White)
            : UITheme.CreateBadge("禁用", UITheme.Error, Color.White);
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
            MessageBox.Show("用户名和密码不能为空", "验证失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _btnCreateUser.Enabled = false;
        _btnCreateUser.Text = "创建中...";

        try
        {
            var (success, message, userId, createdUsername) = await _grpcClient.CreatePasswordUserAsync(username, password, displayName, remark);

            if (success)
            {
                MessageBox.Show($"用户创建成功！\n用户ID: {userId}\n用户名: {createdUsername}", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtNewUsername.Clear();
                _txtNewPassword.Clear();
                _txtNewDisplayName.Clear();
                _txtNewRemark.Clear();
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
            _btnCreateUser.Enabled = true;
            _btnCreateUser.Text = "创建用户";
        }
    }

    private async void BtnQuery_Click(object? sender, EventArgs e)
    {
        var username = _txtQueryUsername.Text.Trim();
        if (string.IsNullOrEmpty(username))
        {
            MessageBox.Show("请输入用户名", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(message, "未找到", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"查询异常: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                MessageBox.Show("备注更新成功", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _currentUser.Remark = remark;
            }
            else
            {
                MessageBox.Show(message, "更新失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"更新异常: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

        var result = MessageBox.Show($"确定要{actionText}用户 \"{_currentUser.Username}\" 吗？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;

        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Text = "处理中...";

        try
        {
            var (success, message) = await _grpcClient.SetUserActiveStatusAsync(_currentUser.UserId, newStatus);

            if (success)
            {
                MessageBox.Show($"用户已{actionText}", "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _currentUser.IsActive = newStatus;
                UpdateStatusBadge(newStatus);
                _btnToggleStatus.Text = newStatus ? "禁用用户" : "启用用户";
                _btnToggleStatus.BackColor = newStatus ? UITheme.Error : UITheme.Success;
            }
            else
            {
                MessageBox.Show(message, "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"操作异常: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
