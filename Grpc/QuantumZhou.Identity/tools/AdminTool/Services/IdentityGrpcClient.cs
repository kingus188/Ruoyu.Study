using System;
using System.Threading.Tasks;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;

namespace AdminTool.Services;

public class IdentityGrpcClient : IDisposable
{
    private GrpcChannel? _channel;
    private AdminGrpcService.AdminGrpcServiceClient? _adminClient;
    private AuthGrpcService.AuthGrpcServiceClient? _authClient;
    private bool _disposed;

    public string ServerAddress { get; private set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
    public bool IsConnected => _channel != null && _adminClient != null && _authClient != null;

    public void Connect(string address)
    {
        Dispose();
        ServerAddress = address;

        var options = new GrpcChannelOptions
        {
            MaxReceiveMessageSize = 16 * 1024 * 1024,
            MaxSendMessageSize = 16 * 1024 * 1024
        };

        _channel = GrpcChannel.ForAddress(address, options);
        _adminClient = new AdminGrpcService.AdminGrpcServiceClient(_channel);
        _authClient = new AuthGrpcService.AuthGrpcServiceClient(_channel);
    }

    public async Task<(bool success, string message)> TestConnectionAsync()
    {
        if (_adminClient == null)
            return (false, "未连接到服务");

        try
        {
            var request = new GetUserByUsernameRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Username = "__test_connection__"
            };

            var response = await _adminClient.GetUserByUsernameAsync(request);

            if (!response.Success && response.Message.Contains("Gateway"))
                return (false, $"凭据验证失败: {response.Message}");

            return (true, "连接成功");
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            return (false, $"连接失败: {ex.Message}");
        }
    }

    public async Task<(bool success, string message, string? userId, string? username)> CreatePasswordUserAsync(
        string username, string password, string displayName, string remark)
    {
        EnsureConnected();

        var request = new CreatePasswordUserRequest
        {
            AppId = AppId,
            AppSecret = AppSecret,
            Username = username,
            Password = password,
            DisplayName = displayName ?? string.Empty,
            Remark = remark ?? string.Empty
        };

        var response = await _adminClient!.CreatePasswordUserAsync(request);
        return (response.Success, response.Message, response.UserId, response.Username);
    }

    public async Task<(bool success, string message, UserDetailInfo? user)> GetUserByUsernameAsync(string username)
    {
        EnsureConnected();

        var request = new GetUserByUsernameRequest
        {
            AppId = AppId,
            AppSecret = AppSecret,
            Username = username
        };

        var response = await _adminClient!.GetUserByUsernameAsync(request);
        return (response.Success, response.Message, response.User);
    }

    public async Task<(bool success, string message)> UpdateUserRemarkAsync(string userId, string remark)
    {
        EnsureConnected();

        var request = new UpdateUserRemarkRequest
        {
            AppId = AppId,
            AppSecret = AppSecret,
            UserId = userId,
            Remark = remark
        };

        var response = await _adminClient!.UpdateUserRemarkAsync(request);
        return (response.Success, response.Message);
    }

    public async Task<(bool success, string message)> SetUserActiveStatusAsync(string userId, bool isActive)
    {
        EnsureConnected();

        var request = new SetUserActiveStatusRequest
        {
            AppId = AppId,
            AppSecret = AppSecret,
            UserId = userId,
            IsActive = isActive
        };

        var response = await _adminClient!.SetUserActiveStatusAsync(request);
        return (response.Success, response.Message);
    }

    public async Task<(bool success, string message, string? newAppId, string? newAppSecret)> CreateAppRegistrationAsync(
        string appName, string? callbackUrl)
    {
        EnsureConnected();

        var request = new CreateAppRegistrationRequest
        {
            AppId = AppId,
            AppSecret = AppSecret,
            AppName = appName,
            CallbackUrl = callbackUrl ?? string.Empty
        };

        var response = await _adminClient!.CreateAppRegistrationAsync(request);
        return (response.Success, response.Message, response.NewAppId, response.NewAppSecret);
    }

    public async Task<(bool success, string message)> RevokeRefreshTokenAsync(string refreshToken)
    {
        EnsureConnected();

        try
        {
            var request = new RevokeRefreshTokenRequest
            {
                RefreshToken = refreshToken
            };

            var response = await _authClient!.RevokeRefreshTokenAsync(request);
            return (response.Success, response.Success ? "Refresh token revoked successfully" : "Failed to revoke refresh token");
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            return (false, $"撤销刷新令牌失败: {ex.Message}");
        }
    }

    public async Task<(bool success, string message, long expiresAt)> RegisterCallbackAsync(
        string appId, string appSecret, string callbackUrl, int ttlSeconds)
    {
        EnsureConnected();

        try
        {
            var request = new RegisterCallbackRequest
            {
                AppId = appId,
                AppSecret = appSecret,
                CallbackUrl = callbackUrl,
                TtlSeconds = ttlSeconds
            };

            var response = await _authClient!.RegisterCallbackAsync(request);
            return (response.Success, response.Message, response.ExpiresAt);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口", 0);
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}", 0);
        }
        catch (Exception ex)
        {
            return (false, $"注册回调失败: {ex.Message}", 0);
        }
    }

    private void EnsureConnected()
    {
        if (_adminClient == null || _authClient == null)
            throw new InvalidOperationException("未连接到服务，请先连接");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _channel?.Dispose();
        _channel = null;
        _adminClient = null;
        _authClient = null;
        _disposed = true;
    }
}
