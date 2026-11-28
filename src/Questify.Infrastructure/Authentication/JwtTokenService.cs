using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Infrastructure.Authentication;

public sealed class JwtTokenService : ITokenService
{
    private readonly JwtTokenConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly SigningCredentials _signingCredentials;

    public JwtTokenService(
        JwtTokenConfiguration configuration,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _configuration = configuration;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration.Secret)),
            SecurityAlgorithms.HmacSha256);
    }

    public JwtTokenService(
        string secret,
        string issuer,
        string audience,
        int accessTokenMinutes,
        TimeProvider? timeProvider = null)
        : this(new JwtTokenConfiguration(secret, issuer, audience, accessTokenMinutes), timeProvider)
    {
    }

    public TokenResult CreateToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var issuedAt = _timeProvider.GetUtcNow();
        var expiresAt = issuedAt.AddMinutes(_configuration.AccessTokenMinutes);
        var token = new JwtSecurityToken(
            issuer: _configuration.Issuer,
            audience: _configuration.Audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(
                    JwtRegisteredClaimNames.Iat,
                    EpochTime.GetIntDate(issuedAt.UtcDateTime).ToString(CultureInfo.InvariantCulture),
                    ClaimValueTypes.Integer64)
            ],
            notBefore: issuedAt.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: _signingCredentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        return new TokenResult(accessToken, expiresAt);
    }
}

public sealed record JwtTokenConfiguration(
    string Secret,
    string Issuer,
    string Audience,
    int AccessTokenMinutes)
{
    public static JwtTokenConfiguration FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var secret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("Jwt:Secret must be configured with at least 32 bytes.");
        }

        var issuer = configuration["Jwt:Issuer"];
        if (string.IsNullOrWhiteSpace(issuer))
        {
            throw new InvalidOperationException("Jwt:Issuer must be configured.");
        }

        var audience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("Jwt:Audience must be configured.");
        }

        var accessTokenMinutes = configuration.GetValue<int?>("Auth:AccessTokenMinutes");
        if (!accessTokenMinutes.HasValue || accessTokenMinutes.Value <= 0)
        {
            throw new InvalidOperationException("Auth:AccessTokenMinutes must be configured with a value greater than zero.");
        }

        return new JwtTokenConfiguration(secret, issuer, audience, accessTokenMinutes.Value);
    }
}
