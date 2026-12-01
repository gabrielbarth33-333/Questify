using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Interfaces;

namespace Questify.Application.UseCases.Users;

public sealed class GetCurrentUserProfileUseCase
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;

    public GetCurrentUserProfileUseCase(
        ICurrentUser currentUser,
        IUserRepository userRepository)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
    }

    public async Task<UserProfileResponse> ExecuteAsync(CancellationToken cancellationToken)
    {
        EnsureAuthenticated();

        var user = await _userRepository.FindByIdAsync(_currentUser.UserId, cancellationToken);
        if (user is null)
        {
            throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        }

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
