using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Moq;
using QuantumZhou.Identity.Contract.Protos;
using QuantumZhou.Identity.Database;
using QuantumZhou.Identity.Database.Entity;
using QuantumZhou.Identity.Domain;
using QuantumZhou.Identity.Domain.Validators;
using QuantumZhou.Identity.Service;
using Xunit;

namespace QuantumZhou.Identity.Tests.Service;

public class AuthServiceImplTests
{
    private static IdentityDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new IdentityDbContext(options);
    }

    private static ILogger<AuthServiceImpl> CreateLogger() => NullLogger<AuthServiceImpl>.Instance;

    private static Mock<IKeyManager> CreateMockKeyManager()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var parameters = rsa.ExportParameters(true);
        var key = new RsaSecurityKey(parameters)
        {
            KeyId = Guid.NewGuid().ToString()
        };

        var mock = new Mock<IKeyManager>();
        mock.Setup(m => m.GetCurrentKey()).Returns(key);
        mock.Setup(m => m.NeedsKeyRotation()).Returns(false);
        return mock;
    }

    private static JwtOptions CreateJwtOptions() => new()
    {
        Issuer = "TestIssuer",
        Audience = "TestAudience",
        TokenExpirationHours = 2
    };

    private static RefreshTokenOptions CreateRefreshTokenOptions() => new()
    {
        RefreshTokenExpirationDays = 7
    };

    private static AuthServiceImpl CreateService(
        IdentityDbContext context,
        IIdentityValidator[]? validators = null,
        ICallbackService? callbackService = null)
    {
        validators ??= new IIdentityValidator[] { new PasswordValidator(context, NullLogger<PasswordValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        return new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            callbackService,
            CreateLogger());
    }

    [Fact]
    public async Task GetToken_WithUnsupportedGrantType_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var service = CreateService(context);
        var request = new GetTokenRequest
        {
            GrantType = "unsupported_type"
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Contains("Unsupported grant_type", response.Message);
    }

    [Fact]
    public async Task GetToken_WithEmptyCredential_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var service = CreateService(context);
        var request = new GetTokenRequest
        {
            GrantType = "password"
            // No credential set
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Username or password cannot be empty", response.Message);
    }

    [Fact]
    public async Task GetToken_WithPasswordCredential_ReturnsToken()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var passwordHash = PasswordHasher.HashPassword("correctpassword");
        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Username = "testuser",
            PasswordHash = passwordHash,
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validators = new IIdentityValidator[] { new PasswordValidator(context, NullLogger<PasswordValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "password",
            Password = new PasswordCredential { Username = "testuser", Password = "correctpassword" }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.True(response.Success);
        Assert.NotEmpty(response.AccessToken);
        Assert.NotEmpty(response.RefreshToken);
        Assert.Equal("testuser", response.UserInfo.Username);
        Assert.Equal(IdentityConstants.AuthMethodPassword, response.UserInfo.AuthMethod);
    }

    [Fact]
    public async Task GetToken_WithWrongPassword_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var passwordHash = PasswordHasher.HashPassword("correctpassword");
        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Username = "testuser",
            PasswordHash = passwordHash,
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validators = new IIdentityValidator[] { new PasswordValidator(context, NullLogger<PasswordValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "password",
            Password = new PasswordCredential { Username = "testuser", Password = "wrongpassword" }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Wrong username or password", response.Message);
    }

    [Fact]
    public async Task GetToken_WithNonexistentUser_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validators = new IIdentityValidator[] { new PasswordValidator(context, NullLogger<PasswordValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "password",
            Password = new PasswordCredential { Username = "nonexistent", Password = "password" }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Wrong username or password", response.Message);
    }

    [Fact]
    public async Task GetToken_WithRefreshTokenCredential_ReturnsNewToken()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var refreshTokenValue = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            TokenValue = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            IsRevoked = false
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validators = new IIdentityValidator[] { new RefreshTokenValidator(context, NullLogger<RefreshTokenValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "refresh_token",
            RefreshToken = new RefreshTokenCredential { RefreshToken = refreshTokenValue }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.True(response.Success);
        Assert.NotEmpty(response.AccessToken);
        // Old refresh token should be revoked and new one issued
        Assert.NotEmpty(response.RefreshToken);
    }

    [Fact]
    public async Task GetToken_WithInvalidRefreshToken_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var validators = new IIdentityValidator[] { new RefreshTokenValidator(context, NullLogger<RefreshTokenValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "refresh_token",
            RefreshToken = new RefreshTokenCredential { RefreshToken = "invalid_token" }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Invalid refresh token", response.Message);
    }

    [Fact]
    public async Task GetToken_WithExpiredRefreshToken_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var refreshTokenValue = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
        var refreshToken = new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            TokenValue = refreshTokenValue,
            CreatedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(-1), // Expired
            IsRevoked = false
        };
        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync();

        var validators = new IIdentityValidator[] { new RefreshTokenValidator(context, NullLogger<RefreshTokenValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "refresh_token",
            RefreshToken = new RefreshTokenCredential { RefreshToken = refreshTokenValue }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Refresh token has expired", response.Message);
    }

    [Fact]
    public async Task GetToken_WithInactiveAccount_ReturnsFailure()
    {
        // Arrange
        var context = CreateInMemoryContext();
        var accountId = Guid.NewGuid();
        var account = new AccountEntity
        {
            Id = accountId,
            IsActive = false, // Inactive
            CreatedAt = DateTime.UtcNow
        };
        context.Accounts.Add(account);

        var passwordHash = PasswordHasher.HashPassword("password");
        var credential = new PasswordCredentialEntity
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Username = "inactiveuser",
            PasswordHash = passwordHash,
            CreatedAt = DateTime.UtcNow
        };
        context.PasswordCredentials.Add(credential);
        await context.SaveChangesAsync();

        var validators = new IIdentityValidator[] { new PasswordValidator(context, NullLogger<PasswordValidator>.Instance) };
        var factory = new ValidatorFactory(validators, NullLogger<ValidatorFactory>.Instance);
        var claimsResolver = new ClaimsResolver(NullLogger<ClaimsResolver>.Instance);

        var service = new AuthServiceImpl(
            CreateMockKeyManager().Object,
            CreateJwtOptions(),
            CreateRefreshTokenOptions(),
            context,
            claimsResolver,
            factory,
            null,
            CreateLogger());

        var request = new GetTokenRequest
        {
            GrantType = "password",
            Password = new PasswordCredential { Username = "inactiveuser", Password = "password" }
        };

        // Act
        var response = await service.GetToken(request, TestServerCallContext.Create());

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Account is disabled", response.Message);
    }
}

// Simple test implementation of ServerCallContext
public class TestServerCallContext : ServerCallContext
{
    private readonly Metadata _requestHeaders;
    private readonly CancellationToken _cancellationToken;
    private readonly Metadata _responseTrailers;
    private readonly AuthContext _authContext;
    private readonly Dictionary<object, object> _userState;
    private WriteOptions? _writeOptions;

    private TestServerCallContext(Metadata requestHeaders, CancellationToken cancellationToken)
    {
        _requestHeaders = requestHeaders;
        _cancellationToken = cancellationToken;
        _responseTrailers = new Metadata();
        _authContext = new AuthContext(string.Empty, new Dictionary<string, List<AuthProperty>>());
        _userState = new Dictionary<object, object>();
    }

    public static TestServerCallContext Create(
        Metadata? requestHeaders = null,
        CancellationToken cancellationToken = default)
    {
        return new TestServerCallContext(requestHeaders ?? new Metadata(), cancellationToken);
    }

    protected override string MethodCore => "TestMethod";
    protected override string HostCore => "TestHost";
    protected override string PeerCore => "TestPeer";
    protected override DateTime DeadlineCore => DateTime.MaxValue;
    protected override Metadata RequestHeadersCore => _requestHeaders;
    protected override CancellationToken CancellationTokenCore => _cancellationToken;
    protected override Metadata ResponseTrailersCore => _responseTrailers;
    protected override Status StatusCore { get; set; }
    protected override WriteOptions? WriteOptionsCore { get => _writeOptions; set => _writeOptions = value; }
    protected override AuthContext AuthContextCore => _authContext;
    protected override Dictionary<object, object> UserStateCore => _userState;

    protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
        throw new NotImplementedException();

    protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) =>
        Task.CompletedTask;
}
