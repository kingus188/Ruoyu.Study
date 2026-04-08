namespace QuantumZhou.Identity.Validators;

public class ValidatorFactory
{
    private readonly IEnumerable<IIdentityValidator> _validators;
    private readonly Dictionary<string, IIdentityValidator> _validatorMap;

    public ValidatorFactory(IEnumerable<IIdentityValidator> validators)
    {
        _validators = validators;
        _validatorMap = _validators.ToDictionary(v => v.GrantType, v => v);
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
