using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class AuthenticationContractTests
{
    [Fact]
    public void RepositoryContract_DefinesExpectedMethods()
    {
        var contract = typeof(IUserRepository);

        AssertMethod(contract, nameof(IUserRepository.ExistsByEmailAsync), typeof(Task<bool>), typeof(string), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.ExistsByUsernameAsync), typeof(Task<bool>), typeof(string), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.FindByLoginAsync), typeof(Task<User>), typeof(string), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.FindByIdAsync), typeof(Task<User>), typeof(Guid), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.FindProgressByUserIdAsync), typeof(Task<UserProgress>), typeof(Guid), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.AddAsync), typeof(Task), typeof(User), typeof(CancellationToken));
        AssertMethod(contract, nameof(IUserRepository.ClassifyRegistrationConflict), typeof(UserRegistrationConflict?), typeof(Exception));
    }

    [Fact]
    public void AuthenticationServices_DefineExpectedMethods()
    {
        AssertMethod(typeof(IPasswordHasher), nameof(IPasswordHasher.Hash), typeof(string), typeof(string));
        AssertMethod(typeof(IPasswordHasher), nameof(IPasswordHasher.Verify), typeof(bool), typeof(string), typeof(string));
        AssertMethod(typeof(ITokenService), nameof(ITokenService.CreateToken), typeof(TokenResult), typeof(User));
    }

    [Fact]
    public void AuthenticationDtos_AreImmutableRecordsWithExpectedShape()
    {
        var register = new RegisterCommand("ana@example.com", "ana.silva", "Ana Silva", "Password@123", "America/Sao_Paulo");
        var login = new LoginCommand("ana@example.com", "Password@123");
        var token = new TokenResult("jwt-token", new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero));
        var user = new UserAuthDto(Guid.NewGuid(), "ana@example.com", "ana.silva", "Ana Silva", "America/Sao_Paulo");
        var response = new AuthResponse(token.AccessToken, token.ExpiresAt, user);

        Assert.Equal("ana@example.com", register.Email);
        Assert.Equal("ana@example.com", login.EmailOrUsername);
        Assert.Equal("jwt-token", token.AccessToken);
        Assert.Equal("ana.silva", user.Username);
        Assert.Equal("America/Sao_Paulo", user.TimeZoneId);
        Assert.Equal("jwt-token", response.AccessToken);
        Assert.Equal("Ana Silva", response.User.DisplayName);

        AssertRecordWithoutSetters<RegisterCommand>();
        AssertRecordWithoutSetters<LoginCommand>();
        AssertRecordWithoutSetters<TokenResult>();
        AssertRecordWithoutSetters<UserAuthDto>();
        AssertRecordWithoutSetters<AuthResponse>();
    }

    private static void AssertMethod(Type type, string methodName, Type expectedReturnType, params Type[] parameterTypes)
    {
        var method = type.GetMethod(methodName, parameterTypes);

        Assert.NotNull(method);
        Assert.Equal(expectedReturnType, method.ReturnType);
    }

    private static void AssertRecordWithoutSetters<T>()
    {
        var type = typeof(T);
        Assert.True(IsRecord(type));

        Assert.All(type.GetProperties(BindingFlags.Instance | BindingFlags.Public), property =>
        {
            Assert.True(property.CanRead);
            Assert.NotNull(property.SetMethod);
            var setMethod = property.SetMethod!;
            var requiredModifiers = setMethod.ReturnParameter.GetRequiredCustomModifiers();
            Assert.Contains(typeof(IsExternalInit), requiredModifiers);
        });
    }

    private static bool IsRecord(Type type)
    {
        return type.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            || type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null;
    }
}

