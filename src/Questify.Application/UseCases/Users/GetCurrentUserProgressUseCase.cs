using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;
using System.Diagnostics.CodeAnalysis;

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

        var localDate = ResolveLocalDate(user.TimeZoneId, _timeProvider.GetUtcNow());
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

    private static DateOnly ResolveLocalDate(string timeZoneId, DateTimeOffset utcNow)
    {
        var timeZone = ResolveTimeZone(timeZoneId);
        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        return DateOnly.FromDateTime(localNow.DateTime);
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (TryFindById(timeZoneId, out var timeZone))
        {
            return timeZone;
        }

        if (TryConvertIanaToWindows(timeZoneId, out var windowsId)
            && TryFindById(windowsId, out timeZone))
        {
            return timeZone;
        }

        throw new InvalidOperationException($"Time zone '{timeZoneId}' is invalid for conversion.");
    }

    private static bool TryFindById(string timeZoneId, out TimeZoneInfo timeZone)
    {
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = null!;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = null!;
            return false;
        }
    }

    private static bool TryConvertIanaToWindows(
        string timeZoneId,
        [NotNullWhen(true)] out string? windowsId)
    {
#pragma warning disable CA1416
        return TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out windowsId);
#pragma warning restore CA1416
    }
}
