using System;
using System.Threading.Tasks;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;

namespace AdminTool.Services;

public class IdentityGrpcClient : IDisposable
{
    private readonly object _lock = new object();
    private GrpcChannel? _channel;
    private AdminGrpcService.AdminGrpcServiceClient? _adminClient;
    private AuthGrpcService.AuthGrpcServiceClient? _authClient;
    private bool _disposed;

    public string ServerAddress { get; private set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public string AppSecret { get; set; } = string.Empty;
    public bool IsConnected
    {
        get
        {
            lock (_lock)
            {
                return _channel != null && _adminClient != null && _authClient != null && !_disposed;
            }
        }
    }

    public void Connect(string address)
    {
        lock (_lock)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(IdentityGrpcClient));

            DisposeInternal();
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
    }

    public async Task<(bool success, string message)> TestConnectionAsync()
    {
        AdminGrpcService.AdminGrpcServiceClient? client;
        lock (_lock)
        {
            client = _adminClient;
        }

        if (client == null)
            return (false, "未连接到服务");

        try
        {
            var request = new GetUserByUsernameRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Username = "__test_connection__"
            };

            var response = await client.GetUserByUsernameAsync(request);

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
        var client = EnsureConnected();

        try
        {
            var request = new CreatePasswordUserRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Username = username,
                Password = password,
                DisplayName = displayName ?? string.Empty,
                Remark = remark ?? string.Empty
            };

            var response = await client.CreatePasswordUserAsync(request);
            return (response.Success, response.Message, response.UserId, response.Username);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口", null, null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}", null, null);
        }
        catch (Exception ex)
        {
            return (false, $"创建用户失败: {ex.Message}", null, null);
        }
    }

    public async Task<(bool success, string message, UserDetailInfo? user)> GetUserByUsernameAsync(string username)
    {
        var client = EnsureConnected();

        try
        {
            var request = new GetUserByUsernameRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Username = username
            };

            var response = await client.GetUserByUsernameAsync(request);
            return (response.Success, response.Message, response.User);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口", null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}", null);
        }
        catch (Exception ex)
        {
            return (false, $"查询用户失败: {ex.Message}", null);
        }
    }

    public async Task<(bool success, string message)> UpdateUserRemarkAsync(string userId, string remark)
    {
        var client = EnsureConnected();

        try
        {
            var request = new UpdateUserRemarkRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                UserId = userId,
                Remark = remark
            };

            var response = await client.UpdateUserRemarkAsync(request);
            return (response.Success, response.Message);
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
            return (false, $"更新备注失败: {ex.Message}");
        }
    }

    public async Task<(bool success, string message)> SetUserActiveStatusAsync(string userId, bool isActive)
    {
        var client = EnsureConnected();

        try
        {
            var request = new SetUserActiveStatusRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                UserId = userId,
                IsActive = isActive
            };

            var response = await client.SetUserActiveStatusAsync(request);
            return (response.Success, response.Message);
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
            return (false, $"更新状态失败: {ex.Message}");
        }
    }

    public async Task<(bool success, string message, string? newAppId, string? newAppSecret)> CreateAppRegistrationAsync(
        string appName, string? callbackUrl)
    {
        var client = EnsureConnected();

        try
        {
            var request = new CreateAppRegistrationRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                AppName = appName,
                CallbackUrl = callbackUrl ?? string.Empty
            };

            var response = await client.CreateAppRegistrationAsync(request);
            return (response.Success, response.Message, response.NewAppId, response.NewAppSecret);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            return (false, "无法连接到服务，请检查地址和端口", null, null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            return (false, $"gRPC 错误: {ex.Status.Detail}", null, null);
        }
        catch (Exception ex)
        {
            return (false, $"创建应用失败: {ex.Message}", null, null);
        }
    }

    public async Task<(bool success, string message)> RevokeRefreshTokenAsync(string refreshToken)
    {
        AuthGrpcService.AuthGrpcServiceClient? client;
        lock (_lock)
        {
            client = _authClient;
        }

        if (client == null)
            return (false, "未连接到服务");

        try
        {
            var request = new RevokeRefreshTokenRequest
            {
                RefreshToken = refreshToken
            };

            var response = await client.RevokeRefreshTokenAsync(request);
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
        AuthGrpcService.AuthGrpcServiceClient? client;
        lock (_lock)
        {
            client = _authClient;
        }

        if (client == null)
            return (false, "未连接到服务", 0);

        try
        {
            var request = new RegisterCallbackRequest
            {
                AppId = appId,
                AppSecret = appSecret,
                CallbackUrl = callbackUrl,
                TtlSeconds = ttlSeconds
            };

            var response = await client.RegisterCallbackAsync(request);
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

    private AdminGrpcService.AdminGrpcServiceClient EnsureConnected()
    {
        AdminGrpcService.AdminGrpcServiceClient? client;
        lock (_lock)
        {
            client = _adminClient;
            if (client == null || _disposed)
                throw new InvalidOperationException("未连接到服务，请先连接");
        }
        return client;
    }

    private void DisposeInternal()
    {
        _channel?.Dispose();
        _channel = null;
        _adminClient = null;
        _authClient = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        lock (_lock)
        {
            if (_disposed) return;
            DisposeInternal();
            _disposed = true;
        }
    }
}
