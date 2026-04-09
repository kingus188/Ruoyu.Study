using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuantumZhou.Identity.Validators;
using Xunit;

namespace QuantumZhou.Identity.Tests.Validators;

public class ValidatorFactoryTests
{
    private static ILogger<ValidatorFactory> CreateLogger() => NullLogger<ValidatorFactory>.Instance;

    [Fact]
    public void GetSupportedGrantTypes_ReturnsAllRegisteredTypes()
    {
        // Arrange
        var validators = new IIdentityValidator[]
        {
            new MockValidator("password"),
            new MockValidator("sms"),
            new MockValidator("refresh_token")
        };
        var factory = new ValidatorFactory(validators, CreateLogger());

        // Act
        var types = factory.GetSupportedGrantTypes().ToList();

        // Assert
        Assert.Contains("password", types);
        Assert.Contains("sms", types);
        Assert.Contains("refresh_token", types);
    }

    [Fact]
    public void IsSupportedGrantType_WithValidType_ReturnsTrue()
    {
        // Arrange
        var validators = new IIdentityValidator[] { new MockValidator("password") };
        var factory = new ValidatorFactory(validators, CreateLogger());

        // Act & Assert
        Assert.True(factory.IsSupportedGrantType("password"));
    }

    [Fact]
    public void IsSupportedGrantType_WithInvalidType_ReturnsFalse()
    {
        // Arrange
        var validators = new IIdentityValidator[] { new MockValidator("password") };
        var factory = new ValidatorFactory(validators, CreateLogger());

        // Act & Assert
        Assert.False(factory.IsSupportedGrantType("invalid"));
    }

    [Fact]
    public void GetValidator_WithValidType_ReturnsValidator()
    {
        // Arrange
        var validators = new IIdentityValidator[] { new MockValidator("password") };
        var factory = new ValidatorFactory(validators, CreateLogger());

        // Act
        var validator = factory.GetValidator("password");

        // Assert
        Assert.NotNull(validator);
        Assert.Equal("password", validator.GrantType);
    }

    [Fact]
    public void GetValidator_WithInvalidType_ReturnsNull()
    {
        // Arrange
        var validators = new IIdentityValidator[] { new MockValidator("password") };
        var factory = new ValidatorFactory(validators, CreateLogger());

        // Act
        var validator = factory.GetValidator("invalid");

        // Assert
        Assert.Null(validator);
    }

    private class MockValidator : IIdentityValidator
    {
        public MockValidator(string grantType) => GrantType = grantType;
        public string GrantType { get; }
        public Task<ValidationResult> ValidateAsync(ValidationRequest request) =>
            Task.FromResult(ValidationResult.Failure("mock"));
    }
}