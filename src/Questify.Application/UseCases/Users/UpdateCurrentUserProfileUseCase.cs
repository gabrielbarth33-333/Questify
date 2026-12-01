using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Application.Validators;
using Questify.Domain.Interfaces;
using System.Diagnostics.CodeAnalysis;

namespace Questify.Application.UseCases.Users;

public sealed class UpdateCurrentUserProfileUseCase
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Use case dependencies are explicit by design.")]
    public UpdateCurrentUserProfileUseCase(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        TimeProvider? timeProvider = null)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<UserProfileResponse> ExecuteAsync(
        UpdateUserProfileCommand command,
        CancellationToken cancellationToken)
    {
        EnsureAuthenticated();
        var normalizedCommand = UpdateUserProfileValidator.ValidateAndNormalize(command);

        var user = await _userRepository.FindByIdAsync(_currentUser.UserId, cancellationToken);
        if (user is null)
        {
            throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        }

        user.UpdateProfile(
            normalizedCommand.DisplayName,
            normalizedCommand.TimeZoneId,
            _timeProvider.GetUtcNow());

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new UserProfileResponse(
            user.Id,
            user.Email,
            user.Username,
            user.DisplayName,
            user.TimeZoneId);
    }

    private void EnsureAuthenticated()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId == Guid.Empty)
        {
            throw new UnauthorizedException(
                "unauthorized",
                "Autenticação obrigatória.");
        }
    }
}
