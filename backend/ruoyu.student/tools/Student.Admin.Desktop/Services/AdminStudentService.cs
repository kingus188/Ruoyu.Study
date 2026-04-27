using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Grpc.Core;
using Grpc.Net.Client;
using Ruoyu.Study.Student.Contract.Protos;

namespace Ruoyu.Study.Student.Admin.Desktop.Services;

internal class AdminStudentService : IDisposable
{
    private static readonly bool _http2UnencryptedEnabled;

    static AdminStudentService()
    {
        AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
        _http2UnencryptedEnabled = AppContext.TryGetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", out var enabled) && enabled;
    }

    private readonly object _lock = new object();
    private GrpcChannel? _channel;
    private StudentLearningGrpcService.StudentLearningGrpcServiceClient? _client;
    private bool _disposed;

    public string ServerAddress { get; private set; } = string.Empty;
    public bool IsConnected
    {
        get
        {
            lock (_lock)
            {
                return _channel != null && _client != null && !_disposed;
            }
        }
    }

    public void Connect(string address)
    {
        lock (_lock)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(AdminStudentService));

            DisposeInternal();
            ServerAddress = address;

            var options = new GrpcChannelOptions
            {
                MaxReceiveMessageSize = 16 * 1024 * 1024,
                MaxSendMessageSize = 16 * 1024 * 1024
            };

            _channel = GrpcChannel.ForAddress(address, options);
            _client = new StudentLearningGrpcService.StudentLearningGrpcServiceClient(_channel);
        }
    }

    public async Task<(bool success, string message)> TestConnectionAsync()
    {
        StudentLearningGrpcService.StudentLearningGrpcServiceClient? client;
        lock (_lock)
        {
            client = _client;
        }

        if (client == null)
            return (false, "Not connected to server");

        try
        {
            var request = new ListStudentProfilesRequest { Page = 1, PageSize = 1 };
            await client.ListStudentProfilesAsync(request);
            return (true, "Connected");
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable)
        {
            return (false, $"Cannot connect to server at {ServerAddress}. Check address and port.");
        }
        catch (RpcException ex)
        {
            return (false, $"gRPC error: Status={ex.StatusCode}, Detail={ex.Status.Detail}");
        }
        catch (Exception ex)
        {
            return (false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task<List<StudentListItem>> GetStudentsAsync(string? nameFilter = null, int? gradeFilter = null, int page = 1, int pageSize = 20)
    {
        var client = EnsureConnected();

        var request = new ListStudentProfilesRequest
        {
            NameFilter = nameFilter ?? string.Empty,
            GradeFilter = gradeFilter ?? 0,
            Page = page,
            PageSize = pageSize
        };

        var response = await client.ListStudentProfilesAsync(request).ConfigureAwait(false);

        return response.Profiles.Select(p => new StudentListItem
        {
            Id = Guid.Parse(p.Id),
            Name = p.Name,
            Grade = p.Grade,
            UserCount = p.UserIds.Count,
            CreatedAt = DateTime.TryParse(p.CreatedAt, out var createdAt) ? createdAt : DateTime.MinValue
        }).ToList();
    }

    public async Task<int> GetStudentCountAsync(string? nameFilter = null, int? gradeFilter = null)
    {
        var client = EnsureConnected();

        var request = new ListStudentProfilesRequest
        {
            NameFilter = nameFilter ?? string.Empty,
            GradeFilter = gradeFilter ?? 0,
            Page = 1,
            PageSize = 1
        };

        var response = await client.ListStudentProfilesAsync(request).ConfigureAwait(false);
        return response.TotalCount;
    }

    public async Task<StudentProfileInfo?> GetStudentByIdAsync(Guid id)
    {
        var client = EnsureConnected();

        try
        {
            var response = await client.GetStudentProfileAsync(new IdRequest { Id = id.ToString() }).ConfigureAwait(false);

            return new StudentProfileInfo
            {
                Id = Guid.Parse(response.Id),
                Name = response.Name,
                Grade = response.Grade,
                CreatedAt = DateTime.TryParse(response.CreatedAt, out var createdAt) ? createdAt : DateTime.MinValue,
                UpdatedAt = DateTime.TryParse(response.UpdatedAt, out var updatedAt) ? updatedAt : DateTime.MinValue,
                UserIds = response.UserIds.ToList()
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<List<string>> GetUserIdsByStudentIdAsync(Guid studentId)
    {
        var client = EnsureConnected();

        var response = await client.GetUsersByStudentIdAsync(new IdRequest { Id = studentId.ToString() }).ConfigureAwait(false);
        return response.UserIds.ToList();
    }

    public async Task<StudentProfileInfo> CreateStudentAsync(string name, int grade, List<string> userIds)
    {
        var client = EnsureConnected();

        var request = new CreateStudentProfileRequest
        {
            Name = name,
            Grade = grade
        };
        request.UserIds.AddRange(userIds);

        var response = await client.CreateStudentProfileAsync(request).ConfigureAwait(false);

        return new StudentProfileInfo
        {
            Id = Guid.Parse(response.Id),
            Name = response.Name,
            Grade = response.Grade,
            CreatedAt = DateTime.TryParse(response.CreatedAt, out var createdAt) ? createdAt : DateTime.MinValue,
            UpdatedAt = DateTime.TryParse(response.UpdatedAt, out var updatedAt) ? updatedAt : DateTime.MinValue,
            UserIds = response.UserIds.ToList()
        };
    }

    public async Task<bool> UpdateStudentAsync(Guid id, string name, int grade, List<string>? userIds = null)
    {
        var client = EnsureConnected();

        var request = new UpdateStudentProfileRequest
        {
            StudentId = id.ToString(),
            Name = name,
            Grade = grade
        };

        if (userIds != null)
            request.UserIds.AddRange(userIds);

        var response = await client.UpdateStudentProfileAsync(request).ConfigureAwait(false);
        return response.Success;
    }

    public async Task<bool> DeleteStudentAsync(Guid id)
    {
        var client = EnsureConnected();

        var response = await client.DeleteStudentProfileAsync(new IdRequest { Id = id.ToString() }).ConfigureAwait(false);
        return response.Success;
    }

    public async Task<bool> LinkUserAsync(Guid studentId, string userId)
    {
        var client = EnsureConnected();

        var request = new LinkUserToStudentRequest
        {
            StudentId = studentId.ToString(),
            UserId = userId
        };

        var response = await client.LinkUserToStudentAsync(request).ConfigureAwait(false);
        return response.Success;
    }

    public async Task<bool> UnlinkUserAsync(Guid studentId, string userId)
    {
        var client = EnsureConnected();

        var request = new UnlinkUserFromStudentRequest
        {
            StudentId = studentId.ToString(),
            UserId = userId
        };

        try
        {
            var response = await client.UnlinkUserFromStudentAsync(request).ConfigureAwait(false);
            return response.Success;
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            return false;
        }
    }

    public async Task<List<StudentListItem>> GetStudentsByUserIdAsync(string userId)
    {
        var client = EnsureConnected();

        var response = await client.GetStudentsByUserIdAsync(new GetStudentsByUserIdRequest { UserId = userId }).ConfigureAwait(false);

        return response.Profiles.Select(p => new StudentListItem
        {
            Id = Guid.Parse(p.Id),
            Name = p.Name,
            Grade = p.Grade,
            UserCount = p.UserIds.Count,
            CreatedAt = DateTime.TryParse(p.CreatedAt, out var createdAt) ? createdAt : DateTime.MinValue
        }).ToList();
    }

    private StudentLearningGrpcService.StudentLearningGrpcServiceClient EnsureConnected()
    {
        lock (_lock)
        {
            if (_client == null || _disposed)
                throw new InvalidOperationException("Not connected to server. Please connect first.");
            return _client;
        }
    }

    private void DisposeInternal()
    {
        try
        {
            _channel?.Dispose();
        }
        catch
        {
        }
        _channel = null;
        _client = null;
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

internal class StudentListItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public int UserCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

internal class StudentProfileInfo
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Grade { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<string> UserIds { get; set; } = new();
}
