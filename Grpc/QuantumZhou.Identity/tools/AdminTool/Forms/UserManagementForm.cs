using System;
using System.Threading.Tasks;
using System.Windows.Forms;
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
    private Label _lblIsActive = null!;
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
        Size = new System.Drawing.Size(820, 580);

        var grpCreate = new GroupBox
        {
            Text = "创建用户",
            Location = new System.Drawing.Point(20, 20),
            Size = new System.Drawing.Size(760, 160)
        };

        grpCreate.Controls.Add(new Label { Text = "用户名:", Location = new System.Drawing.Point(20, 30), Size = new System.Drawing.Size(70, 23) });
        _txtNewUsername = new TextBox { Location = new System.Drawing.Point(90, 27), Size = new System.Drawing.Size(180, 23) };
        grpCreate.Controls.Add(_txtNewUsername);

        grpCreate.Controls.Add(new Label { Text = "密码:", Location = new System.Drawing.Point(290, 30), Size = new System.Drawing.Size(50, 23) });
        _txtNewPassword = new TextBox { Location = new System.Drawing.Point(340, 27), Size = new System.Drawing.Size(180, 23), UseSystemPasswordChar = true };
        grpCreate.Controls.Add(_txtNewPassword);

        grpCreate.Controls.Add(new Label { Text = "显示名称:", Location = new System.Drawing.Point(20, 65), Size = new System.Drawing.Size(70, 23) });
        _txtNewDisplayName = new TextBox { Location = new System.Drawing.Point(90, 62), Size = new System.Drawing.Size(180, 23) };
        grpCreate.Controls.Add(_txtNewDisplayName);

        grpCreate.Controls.Add(new Label { Text = "备注:", Location = new System.Drawing.Point(290, 65), Size = new System.Drawing.Size(50, 23) });
        _txtNewRemark = new TextBox { Location = new System.Drawing.Point(340, 62), Size = new System.Drawing.Size(400, 23) };
        grpCreate.Controls.Add(_txtNewRemark);

        _btnCreateUser = new Button
        {
            Text = "创建用户",
            Location = new System.Drawing.Point(90, 105),
            Size = new System.Drawing.Size(120, 35),
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnCreateUser.Click += BtnCreateUser_Click;
        grpCreate.Controls.Add(_btnCreateUser);

        Controls.Add(grpCreate);

        var grpQuery = new GroupBox
        {
            Text = "查询用户",
            Location = new System.Drawing.Point(20, 200),
            Size = new System.Drawing.Size(760, 70)
        };

        grpQuery.Controls.Add(new Label { Text = "用户名:", Location = new System.Drawing.Point(20, 30), Size = new System.Drawing.Size(70, 23) });
        _txtQueryUsername = new TextBox { Location = new System.Drawing.Point(90, 27), Size = new System.Drawing.Size(250, 23) };
        grpQuery.Controls.Add(_txtQueryUsername);

        _btnQuery = new Button
        {
            Text = "查询",
            Location = new System.Drawing.Point(360, 25),
            Size = new System.Drawing.Size(100, 30),
            BackColor = System.Drawing.Color.SteelBlue,
            ForeColor = System.Drawing.Color.White,
            FlatStyle = FlatStyle.Flat
        };
        _btnQuery.Click += BtnQuery_Click;
        grpQuery.Controls.Add(_btnQuery);

        Controls.Add(grpQuery);

        var grpDetails = new GroupBox
        {
            Text = "用户详情",
            Location = new System.Drawing.Point(20, 290),
            Size = new System.Drawing.Size(760, 230)
        };

        int y = 30;
        grpDetails.Controls.Add(new Label { Text = "用户ID:", Location = new System.Drawing.Point(20, y), Size = new System.Drawing.Size(70, 23) });
        _lblUserId = new Label { Text = "-", Location = new System.Drawing.Point(90, y), Size = new System.Drawing.Size(400, 23), AutoSize = false };
        grpDetails.Controls.Add(_lblUserId);

        y += 30;
        grpDetails.Controls.Add(new Label { Text = "用户名:", Location = new System.Drawing.Point(20, y), Size = new System.Drawing.Size(70, 23) });
        _lblUsername = new Label { Text = "-", Location = new System.Drawing.Point(90, y), Size = new System.Drawing.Size(200, 23) };
        grpDetails.Controls.Add(_lblUsername);

        grpDetails.Controls.Add(new Label { Text = "状态:", Location = new System.Drawing.Point(310, y), Size = new System.Drawing.Size(50, 23) });
        _lblIsActive = new Label { Text = "-", Location = new System.Drawing.Point(360, y), Size = new System.Drawing.Size(100, 23) };
        grpDetails.Controls.Add(_lblIsActive);

        y += 30;
        grpDetails.Controls.Add(new Label { Text = "创建时间:", Location = new System.Drawing.Point(20, y), Size = new System.Drawing.Size(70, 23) });
        _lblCreatedAt = new Label { Text = "-", Location = new System.Drawing.Point(90, y), Size = new System.Drawing.Size(300, 23) };
        grpDetails.Controls.Add(_lblCreatedAt);

        y += 35;
        grpDetails.Controls.Add(new Label { Text = "备注:", Location = new System.Drawing.Point(20, y), Size = new System.Drawing.Size(70, 23) });
        _txtRemark = new TextBox { Location = new System.Drawing.Point(90, y), Size = new System.Drawing.Size(450, 23), Enabled = false };
        grpDetails.Controls.Add(_txtRemark);

        _btnUpdateRemark = new Button
        {
            Text = "更新备注",
            Location = new System.Drawing.Point(560, y - 2),
            Size = new System.Drawing.Size(90, 28),
            Enabled = false
        };
        _btnUpdateRemark.Click += BtnUpdateRemark_Click;
        grpDetails.Controls.Add(_btnUpdateRemark);

        y += 40;
        _btnToggleStatus = new Button
        {
            Text = "启用/禁用",
            Location = new System.Drawing.Point(90, y),
            Size = new System.Drawing.Size(120, 35),
            Enabled = false
        };
        _btnToggleStatus.Click += BtnToggleStatus_Click;
        grpDetails.Controls.Add(_btnToggleStatus);

        Controls.Add(grpDetails);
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
                _lblIsActive.Text = user.IsActive ? "启用" : "禁用";
                _lblIsActive.ForeColor = user.IsActive ? System.Drawing.Color.Green : System.Drawing.Color.Red;
                _lblCreatedAt.Text = DateTimeOffset.FromUnixTimeSeconds(user.CreatedAt).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
                _txtRemark.Text = user.Remark;
                _txtRemark.Enabled = true;
                _btnUpdateRemark.Enabled = true;
                _btnToggleStatus.Enabled = true;
                _btnToggleStatus.Text = user.IsActive ? "禁用用户" : "启用用户";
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
                _lblIsActive.Text = newStatus ? "启用" : "禁用";
                _lblIsActive.ForeColor = newStatus ? System.Drawing.Color.Green : System.Drawing.Color.Red;
                _btnToggleStatus.Text = newStatus ? "禁用用户" : "启用用户";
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
        _lblIsActive.Text = "-";
        _lblIsActive.ForeColor = System.Drawing.Color.Black;
        _lblCreatedAt.Text = "-";
        _txtRemark.Clear();
        _txtRemark.Enabled = false;
        _btnUpdateRemark.Enabled = false;
        _btnToggleStatus.Enabled = false;
        _btnToggleStatus.Text = "启用/禁用";
    }
}
