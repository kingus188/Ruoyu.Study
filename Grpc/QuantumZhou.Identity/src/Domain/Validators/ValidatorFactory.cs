using Microsoft.Extensions.Logging;

namespace QuantumZhou.Identity.Domain.Validators;

public class ValidatorFactory
{
    private readonly IEnumerable<IIdentityValidator> _validators;
    private readonly Dictionary<string, IIdentityValidator> _validatorMap;
    private readonly ILogger<ValidatorFactory> _logger;

    public ValidatorFactory(IEnumerable<IIdentityValidator> validators, ILogger<ValidatorFactory> logger)
    {
        _validators = validators;
        _validatorMap = _validators.ToDictionary(v => v.GrantType, v => v);
        _logger = logger;
        _logger.LogInformation("ValidatorFactory initialized with grant types: {GrantTypes}",
            string.Join(", ", _validatorMap.Keys));
    }

    public IIdentityValidator? GetValidator(string grantType)
    {
        return _validatorMap.GetValueOrDefault(grantType);
    }

    public bool IsSupportedGrantType(string grantType)
    {
        return _validatorMap.ContainsKey(grantType);
    }

    public IEnumerable<string> GetSupportedGrantTypes()
    {
        return _validatorMap.Keys;
    }
}