using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Auth.Contract.Protos;

namespace Ruoyu.Study.Auth.Service;

public class AuthServiceImpl : AuthGrpcService.AuthGrpcServiceBase
{
    private readonly RsaSecurityKey _rsaKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _tokenExpirationHours;

    public AuthServiceImpl(
        RsaSecurityKey rsaKey,
        JwtOptions jwtOptions)
    {
        _rsaKey = rsaKey;
        _issuer = jwtOptions.Issuer;
        _audience = jwtOptions.Audience;
        _tokenExpirationHours = jwtOptions.TokenExpirationHours;
    }

    public override async Task<LoginResponse> LoginByPassword(
        LoginByPasswordRequest request,
        ServerCallContext context)
    {
        // TODO: 从数据库验证用户名密码
        // 这里简化处理，实际应该查询用户表验证密码
        if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            return new LoginResponse
            {
                Success = false,
                Message = "用户名或密码不能为空"
            };
        }

        // 模拟验证通过，实际应查询数据库
        var userId = Guid.NewGuid().ToString();
        var claims = BuildClaims(userId, request.Username, request.ClientType, "Password");

        var token = GenerateJwtToken(claims);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(_tokenExpirationHours).ToUnixTimeSeconds();

        return new LoginResponse
        {
            Success = true,
            Message = "登录成功",
            Token = token,
            ExpiresAt = expiresAt,
            UserInfo = new UserInfo
            {
                UserId = userId,
                Username = request.Username,
                ClientType = request.ClientType,
                AuthMethod = "Password"
            }
        };
    }

    public override async Task<LoginResponse> LoginBySms(
        LoginBySmsRequest request,
        ServerCallContext context)
    {
        // TODO: 从缓存/数据库验证短信验证码
        // 这里简化处理，实际应该验证Redis中的验证码
        if (string.IsNullOrEmpty(request.Phone) || string.IsNullOrEmpty(request.Code))
        {
            return new LoginResponse
            {
                Success = false,
                Message = "手机号或验证码不能为空"
            };
        }

        // 模拟验证通过
        var userId = Guid.NewGuid().ToString();
        var claims = BuildClaims(userId, request.Phone, request.ClientType, "Sms");

        var token = GenerateJwtToken(claims);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(_tokenExpirationHours).ToUnixTimeSeconds();

        return new LoginResponse
        {
            Success = true,
            Message = "登录成功",
            Token = token,
            ExpiresAt = expiresAt,
            UserInfo = new UserInfo
            {
                UserId = userId,
                Phone = request.Phone,
                ClientType = request.ClientType,
                AuthMethod = "Sms"
            }
        };
    }

    private List<Claim> BuildClaims(string userId, string identifier, string clientType, string authMethod)
    {
        return new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Name, identifier),
            new("client_type", clientType ?? "Web"),
            new("auth_method", authMethod),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
    }

    private string GenerateJwtToken(List<Claim> claims)
    {
        var credentials = new SigningCredentials(_rsaKey, SecurityAlgorithms.RsaSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(_tokenExpirationHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public class JwtOptions
{
    public string Issuer { get; set; } = "ruoyu.study.auth";
    public string Audience { get; set; } = "ruoyu.study.microservices";
    public int TokenExpirationHours { get; set; } = 2;
}
