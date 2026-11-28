using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Questify.Domain.Interfaces;

namespace Questify.Application.UseCases.Users;

public sealed class LoginUseCase
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public LoginUseCase(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
    }

    public async Task<AuthResponse> ExecuteAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        var normalized = LoginValidator.ValidateAndNormalize(command);
        var user = await _userRepository.FindByLoginAsync(normalized.EmailOrUsername, cancellationToken);

        if (user is null || !_passwordHasher.Verify(normalized.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("unauthorized", "Credenciais inválidas.");
        }

        var token = _tokenService.CreateToken(user);
        return new AuthResponse(
            token.AccessToken,
            token.ExpiresAt,
            new UserAuthDto(user.Id, user.Email, user.Username, user.DisplayName, user.TimeZoneId));
    }
}
