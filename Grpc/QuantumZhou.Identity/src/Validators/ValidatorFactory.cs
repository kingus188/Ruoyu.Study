namespace Ruoyu.Study.Auth.Validators;

/// <summary>
/// 验证器工厂 - 根据 grant_type 自动路由到对应的验证器
/// </summary>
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
