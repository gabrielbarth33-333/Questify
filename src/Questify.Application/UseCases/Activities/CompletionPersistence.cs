using System.Diagnostics.CodeAnalysis;
using Questify.Application.Abstractions;
using Questify.Application.DTOs;
using Questify.Application.Exceptions;
using Questify.Domain.Entities;

namespace Questify.Application.UseCases.Activities;

public sealed class CompletionPersistence
{
    private readonly IProgressRepository _progressRepository;
    private readonly ICompletionRepository _completionRepository;
    private readonly IXpTransactionRepository _xpTransactionRepository;
    private readonly IUnitOfWork _unitOfWork;

    [SuppressMessage(
        "Major Code Smell",
        "S107:Methods should not have too many parameters",
        Justification = "Persistence owns the four cohesive transactional collaborators.")]
    public CompletionPersistence(
        IProgressRepository progressRepository,
        ICompletionRepository completionRepository,
        IXpTransactionRepository xpTransactionRepository,
        IUnitOfWork unitOfWork)
    {
        _progressRepository = progressRepository ?? throw new ArgumentNullException(nameof(progressRepository));
        _completionRepository = completionRepository ?? throw new ArgumentNullException(nameof(completionRepository));
        _xpTransactionRepository = xpTransactionRepository ?? throw new ArgumentNullException(nameof(xpTransactionRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task<CompletionResponse> ExecuteAsync(
        CompletionContext context,
        CancellationToken cancellationToken)
    {
        CompletionResponse? response = null;
        await _unitOfWork.ExecuteInTransactionAsync(
            async token => response = await PersistAsync(context, token),
            cancellationToken);
        return response
            ?? throw new InvalidOperationException("The completion transaction did not produce a response.");
    }

    private async Task<CompletionResponse> PersistAsync(
        CompletionContext context,
        CancellationToken cancellationToken)
    {
        await EnsureNotCompletedAsync(context, cancellationToken);
        var progress = await LoadProgressAsync(context.UserId, cancellationToken);
        var xpAwarded = await CalculateXpAsync(context, cancellationToken);
        var completion = CreateCompletion(context, xpAwarded);
        await _completionRepository.AddAsync(completion, cancellationToken);
        if (xpAwarded > 0)
        {
            await _xpTransactionRepository.AddAsync(
                CreateLedger(context, completion, xpAwarded),
                cancellationToken);
        }

        return ApplyProgress(new CompletionProgressInput(context, completion, progress, xpAwarded));
    }

    private async Task EnsureNotCompletedAsync(
        CompletionContext context,
        CancellationToken cancellationToken)
    {
        var existing = await _completionRepository.GetByOccurrenceAsync(
            context.Activity.Id,
            context.UserId,
            context.OccurrenceDate,
            cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException(
                "occurrence_already_completed",
                "A ocorrência já foi concluída.");
        }
    }

    private async Task<UserProgress> LoadProgressAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await _progressRepository.FindForUpdateAsync(userId, cancellationToken)
            ?? throw new NotFoundException(
                "progress_not_found",
                "Progresso do usuário não encontrado.");

    private async Task<int> CalculateXpAsync(
        CompletionContext context,
        CancellationToken cancellationToken)
    {
        var usedToday = await _completionRepository.SumXpAwardedOnLocalDateAsync(
            context.UserId,
            context.Timing.LocalDate,
            cancellationToken);
        return Math.Min(context.Activity.XpReward, Math.Max(0, 500 - usedToday));
    }

    private static ActivityCompletion CreateCompletion(
        CompletionContext context,
        int xpAwarded) =>
        ActivityCompletion.Create(
            context.Activity.Id,
            context.UserId,
            context.OccurrenceDate,
            context.Timing.Now,
            context.Timing.LocalDate,
            xpAwarded,
            context.Activity.EstimatedDurationMinutes,
            context.Activity.Category);

    private static XpTransaction CreateLedger(
        CompletionContext context,
        ActivityCompletion completion,
        int xpAwarded) =>
        XpTransaction.CreateActivityCompletion(
            context.UserId,
            completion.Id,
            xpAwarded,
            context.Timing.Now);

    private static CompletionResponse ApplyProgress(CompletionProgressInput input)
    {
        var update = input.Progress.AddXp(input.XpAwarded, input.Context.Timing.Now);
        input.Progress.RegisterActivityDay(input.Context.Timing.LocalDate);
        return new CompletionResponse(
            input.Completion.Id,
            input.Completion.ActivityId,
            input.Completion.OccurrenceDate,
            input.Completion.CompletedAt,
            input.Completion.XpAwarded,
            input.XpAwarded < input.Context.Activity.XpReward,
            update.CurrentTotalXp,
            update.CurrentLevel,
            update.LeveledUp,
            input.Progress.CurrentStreak);
    }
}

internal sealed record CompletionProgressInput(
    CompletionContext Context,
    ActivityCompletion Completion,
    UserProgress Progress,
    int XpAwarded);

