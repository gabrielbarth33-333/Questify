using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;

namespace Questify.Application.UseCases.Activities;

public sealed class CompletionPreparation
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IActivityRepository _activityRepository;
    private readonly CompletionClock _clock;

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "Preparation owns the four cohesive read-side collaborators.")]
    public CompletionPreparation(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IActivityRepository activityRepository,
        CompletionClock clock)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _activityRepository = activityRepository ?? throw new ArgumentNullException(nameof(activityRepository));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<CompletionContext> PrepareAsync(
        CompleteOccurrenceCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ActivityUseCaseSupport.EnsureAuthenticated(_currentUser);
        var user = await _userRepository.FindByIdAsync(_currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        var timing = _clock.GetTiming(user.TimeZoneId);
        var activity = await _activityRepository.FindOwnedByIdAsync(
                _currentUser.UserId,
                command.ActivityId,
                cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        EnsureCanBeCompleted(activity);
        var occurrenceDate = OccurrenceResolver.ResolveForCompletion(activity, timing.LocalDate);
        return new CompletionContext(_currentUser.UserId, activity, occurrenceDate, timing);
    }

    private static void EnsureCanBeCompleted(Activity activity)
    {
        if (activity.Status == Domain.ValueObjects.ActivityStatus.Archived)
        {
            throw new ConflictException(
                "activity_archived",
                "Atividades arquivadas não podem ser concluídas.");
        }
    }
}
