using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;
using Questify.Domain.Events;
using Questify.Domain.Interfaces;
using Questify.Domain.Services;

namespace Questify.Application.UseCases.Activities;

public sealed class CompleteOccurrenceUseCase
{
    private const int DailyXpCap = 500;
    private const int MaximumAttempts = 3;
    private const string ConcurrencyConflictCode = "concurrency_conflict";
    private const string ConcurrencyConflictMessage =
        "Não foi possível concluir a ocorrência devido a um conflito de concorrência.";

    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly IActivityRepository _activityRepository;
    private readonly IProgressRepository _progressRepository;
    private readonly ICompletionRepository _completionRepository;
    private readonly IXpTransactionRepository _xpTransactionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEventDispatcher _eventDispatcher;
    private readonly TimeProvider _timeProvider;

    [SuppressMessage(
        "Maintainability",
        "CA1502:AvoidExcessiveComplexity",
        Justification = "The constructor validates the complete dependency aggregate.")]
    public CompleteOccurrenceUseCase(
        CompleteOccurrenceDependencies dependencies,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        _currentUser = dependencies.CurrentUser ?? throw new ArgumentNullException(nameof(dependencies));
        _userRepository = dependencies.UserRepository ?? throw new ArgumentNullException(nameof(dependencies));
        _activityRepository = dependencies.ActivityRepository ?? throw new ArgumentNullException(nameof(dependencies));
        _progressRepository = dependencies.ProgressRepository ?? throw new ArgumentNullException(nameof(dependencies));
        _completionRepository = dependencies.CompletionRepository ?? throw new ArgumentNullException(nameof(dependencies));
        _xpTransactionRepository = dependencies.XpTransactionRepository ?? throw new ArgumentNullException(nameof(dependencies));
        _unitOfWork = dependencies.UnitOfWork ?? throw new ArgumentNullException(nameof(dependencies));
        _eventDispatcher = dependencies.EventDispatcher ?? throw new ArgumentNullException(nameof(dependencies));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    [SuppressMessage(
        "Major Code Smell",
        "S138:Methods should not have more than 30 lines",
        Justification = "The orchestration keeps the transaction and publication boundary explicit.")]
    public async Task<CompletionResponse> ExecuteAsync(
        CompleteOccurrenceCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ActivityUseCaseSupport.EnsureAuthenticated(_currentUser);

        var user = await _userRepository.FindByIdAsync(_currentUser.UserId, cancellationToken)
            ?? throw new NotFoundException("user_not_found", "Usuário não encontrado.");
        var now = _timeProvider.GetUtcNow();
        var localDate = LocalDateCalculator.GetDate(_timeProvider, user.TimeZoneId);
        var activity = await _activityRepository.FindOwnedActiveByIdAsync(
                _currentUser.UserId,
                command.ActivityId,
                cancellationToken)
            ?? throw new NotFoundException("activity_not_found", "Atividade não encontrada.");
        var occurrenceDate = OccurrenceResolver.ResolveForCompletion(activity, localDate);

        CompletionResponse? response = null;
        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            try
            {
                await _unitOfWork.ExecuteInTransactionAsync(
                    token => CompleteInTransactionAsync(
                        activity,
                        occurrenceDate,
                        localDate,
                        now,
                        result => response = result,
                        token),
                    cancellationToken);
                break;
            }

            catch (ConflictException exception) when (exception.Code == ConcurrencyConflictCode)
            {
                if (attempt == MaximumAttempts)
                {
                    throw new ConflictException(
                        ConcurrencyConflictCode,
                        ConcurrencyConflictMessage);
                }
            }
        }

        var completed = response
            ?? throw new InvalidOperationException("The completion transaction did not produce a response.");
        await _eventDispatcher.PublishAsync(
            new ActivityCompleted(
                completed.ActivityId,
                _currentUser.UserId,
                completed.CompletionId,
                completed.OccurrenceDate,
                completed.XpAwarded,
                localDate),
            cancellationToken);
        return completed;
    }

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "The transaction receives the complete immutable completion context.")]
    [SuppressMessage(
        "Major Code Smell",
        "S138:Methods should not have more than 30 lines",
        Justification = "The method is the atomic completion boundary and must keep all writes together.")]
    private async Task CompleteInTransactionAsync(
        Activity activity,
        DateOnly occurrenceDate,
        DateOnly localDate,
        DateTimeOffset now,
        Action<CompletionResponse> captureResponse,
        CancellationToken cancellationToken)
    {
        var existing = await _completionRepository.GetByOccurrenceAsync(
            activity.Id,
            _currentUser.UserId,
            occurrenceDate,
            cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException(
                "occurrence_already_completed",
                "A ocorrência já foi concluída.");
        }

        var progress = await _progressRepository.FindForUpdateAsync(
                _currentUser.UserId,
                cancellationToken)
            ?? throw new NotFoundException(
                "progress_not_found",
                "Progresso do usuário não encontrado.");
        var usedToday = await _completionRepository.SumXpAwardedOnLocalDateAsync(
            _currentUser.UserId,
            localDate,
            cancellationToken);
        var remaining = Math.Max(0, DailyXpCap - usedToday);
        var xpAwarded = Math.Min(activity.XpReward, remaining);
        var completion = ActivityCompletion.Create(
            activity.Id,
            _currentUser.UserId,
            occurrenceDate,
            now,
            localDate,
            xpAwarded,
            activity.EstimatedDurationMinutes,
            activity.Category);

        await _completionRepository.AddAsync(completion, cancellationToken);
        if (xpAwarded > 0)
        {
            await _xpTransactionRepository.AddAsync(
                XpTransaction.CreateActivityCompletion(
                    _currentUser.UserId,
                    completion.Id,
                    xpAwarded,
                    now),
                cancellationToken);
        }

        var progressUpdate = progress.AddXp(xpAwarded, now);
        progress.RegisterActivityDay(localDate);
        captureResponse(new CompletionResponse(
            completion.Id,
            completion.ActivityId,
            completion.OccurrenceDate,
            completion.CompletedAt,
            completion.XpAwarded,
            xpAwarded < activity.XpReward,
            progressUpdate.CurrentTotalXp,
            progressUpdate.CurrentLevel,
            progressUpdate.LeveledUp,
            progress.CurrentStreak));
    }
}

public sealed class CompleteOccurrenceDependencies
{
    public ICurrentUser CurrentUser { get; init; } = null!;

    public IUserRepository UserRepository { get; init; } = null!;

    public IActivityRepository ActivityRepository { get; init; } = null!;

    public IProgressRepository ProgressRepository { get; init; } = null!;

    public ICompletionRepository CompletionRepository { get; init; } = null!;

    public IXpTransactionRepository XpTransactionRepository { get; init; } = null!;

    public IUnitOfWork UnitOfWork { get; init; } = null!;

    public IEventDispatcher EventDispatcher { get; init; } = null!;
}
