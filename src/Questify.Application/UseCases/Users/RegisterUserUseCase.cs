using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;

namespace Questify.Application.UseCases.Users;

public sealed class RegisterUserUseCase
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Use case dependencies are explicit by design.")]
    public RegisterUserUseCase(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IUnitOfWork unitOfWork,
        TimeProvider? timeProvider = null)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        _tokenService = tokenService ?? throw new ArgumentNullException(nameof(tokenService));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<AuthResponse> ExecuteAsync(RegisterCommand command, CancellationToken cancellationToken)
    {
        var normalized = RegisterUserValidator.ValidateAndNormalize(command);
        await EnsureUserDoesNotExistAsync(normalized, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var user = CreateUser(normalized, now);
        await PersistUserWithProgressAsync(user, now, cancellationToken);
        var token = _tokenService.CreateToken(user);
        return new AuthResponse(token, new UserAuthDto(user.Id, user.Email, user.Username, user.DisplayName));
    }

    private async Task EnsureUserDoesNotExistAsync(RegisterCommand command, CancellationToken cancellationToken)
    {
        if (await _userRepository.ExistsByEmailAsync(command.Email, cancellationToken))
        {
            throw new ConflictException("email_already_registered", "E-mail já cadastrado.");
        }

        if (await _userRepository.ExistsByUsernameAsync(command.Username, cancellationToken))
        {
            throw new ConflictException("username_already_taken", "Username já em uso.");
        }
    }

    private User CreateUser(RegisterCommand command, DateTimeOffset now)
    {
        var passwordHash = _passwordHasher.Hash(command.Password);
        return User.Create(
            command.Email,
            command.Username,
            command.DisplayName,
            passwordHash,
            command.TimeZoneId,
            now);
    }

    private async Task PersistUserWithProgressAsync(User user, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await _userRepository.AddAsync(user, cancellationToken);
        await _userRepository.AddProgressAsync(UserProgress.Create(user.Id, now), cancellationToken);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (TryMapUniqueViolation(exception, out var conflict))
        {
            throw conflict;
        }
    }

    private static bool TryMapUniqueViolation(Exception exception, out ConflictException conflict)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var message = CollectExceptionMessages(exception);
        if (message.Contains("ix_users_email", StringComparison.OrdinalIgnoreCase)
            || message.Contains("email", StringComparison.OrdinalIgnoreCase))
        {
            conflict = new ConflictException("email_already_registered", "E-mail já cadastrado.");
            return true;
        }

        if (message.Contains("ix_users_username", StringComparison.OrdinalIgnoreCase)
            || message.Contains("username", StringComparison.OrdinalIgnoreCase))
        {
            conflict = new ConflictException("username_already_taken", "Username já em uso.");
            return true;
        }

        conflict = null!;
        return false;
    }

    private static string CollectExceptionMessages(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(Environment.NewLine, messages);
    }
}
