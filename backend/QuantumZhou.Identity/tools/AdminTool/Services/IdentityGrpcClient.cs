using System;
using System.Threading.Tasks;
using AdminTool.Helpers;
using Grpc.Net.Client;
using QuantumZhou.Identity.Contract.Protos;

namespace AdminTool.Services;

public class IdentityGrpcClient : IDisposable
{
    private static readonly bool _http2UnencryptedEnabled;

    static IdentityGrpcClient()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
        _http2UnencryptedEnabled = AppContext.TryGetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", out var enabled) && enabled;
        Logger.Info($"Static constructor: Http2UnencryptedSupport={_http2UnencryptedEnabled}");
    }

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
            {
                Logger.Error("Attempted to connect after client was disposed");
                throw new ObjectDisposedException(nameof(IdentityGrpcClient));
            }

            Logger.Info($"Connecting to {address}, Http2UnencryptedSupport={_http2UnencryptedEnabled}");
            DisposeInternal();
            ServerAddress = address;

            var options = new GrpcChannelOptions
            {
                MaxReceiveMessageSize = 16 * 1024 * 1024,
                MaxSendMessageSize = 16 * 1024 * 1024
            };

            try
            {
                _channel = GrpcChannel.ForAddress(address, options);
                _adminClient = new AdminGrpcService.AdminGrpcServiceClient(_channel);
                _authClient = new AuthGrpcService.AuthGrpcServiceClient(_channel);
                Logger.Info($"gRPC channel created for {address}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to create gRPC channel: {ex.GetType().FullName}: {ex.Message}", ex);
                throw;
            }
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
        {
            Logger.Error("TestConnectionAsync called but admin client is null");
            return (false, "未连接到服务");
        }

        try
        {
            Logger.Info($"Testing connection with AppId={AppId}, ServerAddress={ServerAddress}");
            var request = new GetUserByUsernameRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Username = "__test_connection__"
            };

            Logger.Info("Calling GetUserByUsernameAsync...");
            var response = await client.GetUserByUsernameAsync(request);

            if (!response.Success && response.Message.Contains("Gateway"))
            {
                Logger.Warn($"Connection test returned Gateway error: {response.Message}");
                return (false, $"凭据验证失败: {response.Message}");
            }

            Logger.Info("Connection test successful");
            return (true, "连接成功");
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            Logger.Error($"Connection unavailable: Status={ex.StatusCode}, Detail={ex.Status.Detail}, DebugException={ex.Status.DebugException?.Message}");
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"gRPC error during connection test: StatusCode={ex.StatusCode}, Detail={ex.Status.Detail}, Status={ex.Status}, DebugException={ex.Status.DebugException?.GetType().FullName}:{ex.Status.DebugException?.Message}\nInnerException: {ex.InnerException?.GetType().FullName}:{ex.InnerException?.Message}\nStackTrace: {ex.StackTrace}");
            return (false, $"gRPC 错误: Status={ex.StatusCode}, Detail={ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            Logger.Error($"Unexpected error during connection test: Type={ex.GetType().FullName}, Message={ex.Message}, InnerException={ex.InnerException?.GetType().FullName}:{ex.InnerException?.Message}\nStackTrace: {ex.StackTrace}");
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
            Logger.Error($"CreatePasswordUser unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口", null, null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"CreatePasswordUser gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}", null, null);
        }
        catch (Exception ex)
        {
            Logger.Error($"CreatePasswordUser unexpected error: {ex.Message}", ex);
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
            Logger.Error($"GetUserByUsername unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口", null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"GetUserByUsername gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}", null);
        }
        catch (Exception ex)
        {
            Logger.Error($"GetUserByUsername unexpected error: {ex.Message}", ex);
            return (false, $"查询用户失败: {ex.Message}", null);
        }
    }

    public async Task<(bool success, string message, UserDetailInfo? user)> GetUserByPhoneAsync(string phone)
    {
        var client = EnsureConnected();

        try
        {
            var request = new GetUserByPhoneRequest
            {
                AppId = AppId,
                AppSecret = AppSecret,
                Phone = phone
            };

            var response = await client.GetUserByPhoneAsync(request);
            return (response.Success, response.Message, response.User);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
        {
            Logger.Error($"GetUserByPhone unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口", null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"GetUserByPhone gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}", null);
        }
        catch (Exception ex)
        {
            Logger.Error($"GetUserByPhone unexpected error: {ex.Message}", ex);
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
            Logger.Error($"UpdateUserRemark unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"UpdateUserRemark gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            Logger.Error($"UpdateUserRemark unexpected error: {ex.Message}", ex);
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
            Logger.Error($"SetUserActiveStatus unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"SetUserActiveStatus gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            Logger.Error($"SetUserActiveStatus unexpected error: {ex.Message}", ex);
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
            Logger.Error($"CreateAppRegistration unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口", null, null);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"CreateAppRegistration gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}", null, null);
        }
        catch (Exception ex)
        {
            Logger.Error($"CreateAppRegistration unexpected error: {ex.Message}", ex);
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
        {
            Logger.Error("RevokeRefreshTokenAsync called but auth client is null");
            return (false, "未连接到服务");
        }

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
            Logger.Error($"RevokeRefreshToken unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口");
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"RevokeRefreshToken gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            Logger.Error($"RevokeRefreshToken unexpected error: {ex.Message}", ex);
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
        {
            Logger.Error("RegisterCallbackAsync called but auth client is null");
            return (false, "未连接到服务", 0);
        }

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
            Logger.Error($"RegisterCallback unavailable: {ex.Status.Detail}");
            return (false, "无法连接到服务，请检查地址和端口", 0);
        }
        catch (Grpc.Core.RpcException ex)
        {
            Logger.Error($"RegisterCallback gRPC error: {ex.Status.Detail}");
            return (false, $"gRPC 错误: {ex.Status.Detail}", 0);
        }
        catch (Exception ex)
        {
            Logger.Error($"RegisterCallback unexpected error: {ex.Message}", ex);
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
            {
                Logger.Error("EnsureConnected called but not connected");
                throw new InvalidOperationException("未连接到服务，请先连接");
            }
        }
        return client;
    }

    private void DisposeInternal()
    {
        try
        {
            _channel?.Dispose();
            Logger.Info("gRPC channel disposed");
        }
        catch (Exception ex)
        {
            Logger.Error($"Error disposing gRPC channel: {ex.Message}", ex);
        }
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
            Logger.Info("IdentityGrpcClient disposed");
        }
    }
}
