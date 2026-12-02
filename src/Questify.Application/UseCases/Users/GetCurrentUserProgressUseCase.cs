using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;

namespace Questify.Application.UseCases.Users;

public sealed class GetCurrentUserProgressUseCase
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly TimeProvider _timeProvider;

    public GetCurrentUserProgressUseCase(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        TimeProvider? timeProvider = null)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<UserProgressResponse> ExecuteAsync(CancellationToken cancellationToken)
    {
        EnsureAuthenticated();

        var user = await _userRepository.FindByIdAsync(_currentUser.UserId, cancellationToken);
        if (user is null)
        {
            throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        }

        var progress = await _userRepository.FindProgressByUserIdAsync(user.Id, cancellationToken);
        if (progress is null)
        {
            throw new NotFoundException("progress_not_found", "Progresso do usuário não encontrado.");
        }

        var localDate = LocalDateCalculator.GetDate(_timeProvider, user.TimeZoneId);
        var level = LevelCalculator.Calculate(progress.TotalXp);
        var currentStreak = EffectiveStreakCalculator.Calculate(
            progress.CurrentStreak,
            progress.LastActiveDate,
            localDate);

        return new UserProgressResponse
        {
            TotalXp = progress.TotalXp,
            Level = level.Level,
            XpIntoLevel = level.XpIntoLevel,
            XpForNextLevel = level.XpForNextLevel,
            ProgressPercent = level.ProgressPercent,
            CurrentStreak = currentStreak,
            LongestStreak = progress.LongestStreak
        };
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
