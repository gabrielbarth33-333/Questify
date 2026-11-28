using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Questify.API.Extensions;
using Questify.Domain.Entities;
using Questify.Infrastructure;
using Questify.Infrastructure.Authentication;
using Xunit;

namespace Questify.UnitTests.Infrastructure;

public sealed class JwtTokenServiceTests
{
    [Fact]
    public void CreateTokenContainsRequiredClaimsAndIssuedAt()
    {
        var issuedAt = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var user = CreateUser();
        var service = new JwtTokenService(
            "questify-test-secret-with-at-least-thirty-two-bytes",
            "Questify.Test",
            "Questify.Client",
            60,
            new FakeTimeProvider(issuedAt));

        var result = service.CreateToken(user);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);
        var iatClaim = token.Claims.Single(claim => claim.Type == JwtRegisteredClaimNames.Iat);

        Assert.Equal(user.Id.ToString(), token.Subject);
        Assert.Contains(token.Claims, claim => claim.Type == "email" && claim.Value == user.Email);
        Assert.Contains(token.Claims, claim => claim.Type == JwtRegisteredClaimNames.Jti);
        Assert.Equal(
            EpochTime.GetIntDate(issuedAt.UtcDateTime),
            long.Parse(iatClaim.Value, CultureInfo.InvariantCulture));
        Assert.True(result.ExpiresAt > issuedAt);
        Assert.Equal(result.ExpiresAt.UtcDateTime, token.ValidTo, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AddInfrastructureThrowsWhenJwtSecretIsMissing()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(secret: null);

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddInfrastructure(configuration));

        Assert.Contains("Jwt:Secret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddInfrastructureThrowsWhenJwtSecretIsTooShort()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfiguration(secret: "too-short-secret");

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddInfrastructure(configuration));

        Assert.Contains("at least 32 bytes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddQuestifyApiServicesConfiguresJwtValidationSettings()
    {
        var services = new ServiceCollection();
        services.AddQuestifyApiServices(
            BuildConfiguration("questify-test-secret-with-at-least-thirty-two-bytes"),
            new TestHostEnvironment());

        using var provider = services.BuildServiceProvider();
        var optionsMonitor = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>();
        var options = optionsMonitor.Get(JwtBearerDefaults.AuthenticationScheme);
        var parameters = options.TokenValidationParameters;

        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateAudience);
        Assert.True(parameters.ValidateIssuerSigningKey);
        Assert.True(parameters.ValidateLifetime);
        Assert.Equal("Questify.Test", parameters.ValidIssuer);
        Assert.Equal("Questify.Client", parameters.ValidAudience);
        Assert.True(parameters.ClockSkew <= TimeSpan.FromMinutes(1));
        Assert.NotNull(parameters.IssuerSigningKey);
    }

    private static IConfiguration BuildConfiguration(string? secret)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Port=5432;Database=questify_test;Username=questify;Password=questify",
                ["Jwt:Secret"] = secret,
                ["Jwt:Issuer"] = "Questify.Test",
                ["Jwt:Audience"] = "Questify.Client",
                ["Auth:AccessTokenMinutes"] = "60",
                ["Cors:AllowedOrigins:0"] = "http://localhost:3000"
            })
            .Build();
    }

    private static User CreateUser()
    {
        return User.Create(
            "ana@example.com",
            "ana.silva",
            "Ana Silva",
            "password-hash",
            "UTC",
            new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Questify.UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
