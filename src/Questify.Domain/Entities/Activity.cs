using Questify.Domain.Exceptions;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed class Activity
{
    private Activity()
    {
        Title = string.Empty;
        Status = ActivityStatus.Active;
        CreatedAt = DateTime.UnixEpoch;
        UpdatedAt = DateTime.UnixEpoch;
    }

    public Guid Id { get; private set; }

    public Guid? OwnerUserId { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public Guid? GroupId { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public ActivityCategory Category { get; private set; }

    public Weight Weight { get; private set; }

    public Difficulty Difficulty { get; private set; }

    public int? EstimatedDurationMinutes { get; private set; }

    public int XpReward { get; private set; }

    public RecurrenceRule RecurrenceRule { get; private set; } = null!;

    public ActivityStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? ArchivedAt { get; private set; }

    public static Activity Create(ActivityDraft draft, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ValidateDraft(draft);
        var utcNow = now.UtcDateTime;
        return new Activity
        {
            Id = Guid.NewGuid(),
            OwnerUserId = draft.OwnerUserId,
            CreatedByUserId = draft.CreatedByUserId,
            GroupId = draft.GroupId,
            Title = NormalizeTitle(draft.Title),
            Description = NormalizeDescription(draft.Description),
            Category = draft.Category,
            Weight = draft.Weight,
            Difficulty = draft.Difficulty,
            EstimatedDurationMinutes = draft.EstimatedDurationMinutes,
            XpReward = draft.XpReward,
            RecurrenceRule = draft.RecurrenceRule,
            Status = ActivityStatus.Active,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
            ArchivedAt = null
        };
    }

    public void Update(ActivityDraft draft, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (Status == ActivityStatus.Archived)
        {
            throw new DomainException("activity_archived", "Atividades arquivadas não podem ser atualizadas.");
        }

        ValidateDraft(draft);
        Title = NormalizeTitle(draft.Title);
        Description = NormalizeDescription(draft.Description);
        Category = draft.Category;
        Weight = draft.Weight;
        Difficulty = draft.Difficulty;
        EstimatedDurationMinutes = draft.EstimatedDurationMinutes;
        XpReward = draft.XpReward;
        RecurrenceRule = draft.RecurrenceRule;
        UpdatedAt = now.UtcDateTime;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status == ActivityStatus.Archived)
        {
            return;
        }

        var utcNow = now.UtcDateTime;
        Status = ActivityStatus.Archived;
        ArchivedAt = utcNow;
        UpdatedAt = utcNow;
    }

    private static void ValidateDraft(ActivityDraft draft)
    {
        ValidateIdentity(draft);
        ValidateText(draft);
        ValidateActivityValues(draft);
        ArgumentNullException.ThrowIfNull(draft.RecurrenceRule);
    }

    private static void ValidateIdentity(ActivityDraft draft)
    {
        ValidateScope(draft);

        if (draft.CreatedByUserId == Guid.Empty)
        {
            throw new ArgumentException("O criador é obrigatório.", nameof(draft));
        }

        if (draft.OwnerUserId is not null && draft.OwnerUserId != draft.CreatedByUserId)
        {
            throw new DomainException(
                "activity_identity_mismatch",
                "O proprietário e o criador devem ser o mesmo usuário.");
        }
    }

    private static void ValidateScope(ActivityDraft draft)
    {
        if (draft.OwnerUserId is null && draft.GroupId is null)
        {
            throw new ArgumentException("O proprietário ou grupo é obrigatório.", nameof(draft));
        }

        if (draft.OwnerUserId is not null && draft.GroupId is not null)
        {
            throw new DomainException(
                "activity_identity_mismatch",
                "A atividade não pode ter proprietário pessoal e grupo.");
        }

        if (draft.OwnerUserId == Guid.Empty)
        {
            throw new ArgumentException("O proprietário é inválido.", nameof(draft));
        }

        if (draft.GroupId == Guid.Empty)
        {
            throw new ArgumentException("O grupo é inválido.", nameof(draft));
        }
    }

    private static void ValidateText(ActivityDraft draft)
    {
        var title = draft.Title?.Trim() ?? string.Empty;
        if (title.Length is < 3 or > 100)
        {
            throw new ArgumentException("O título deve ter entre 3 e 100 caracteres.", nameof(draft));
        }

        if (draft.Description?.Trim().Length > 1000)
        {
            throw new ArgumentException("A descrição deve ter no máximo 1000 caracteres.", nameof(draft));
        }
    }

    private static void ValidateActivityValues(ActivityDraft draft)
    {
        if (!Enum.IsDefined(draft.Category))
        {
            throw new ArgumentException("A categoria é inválida.", nameof(draft));
        }

        if (draft.EstimatedDurationMinutes is < 1 or > 1440)
        {
            throw new ArgumentOutOfRangeException(nameof(draft), "A duração deve estar entre 1 e 1440 minutos.");
        }

        if (draft.XpReward is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(draft), "A recompensa deve estar entre 1 e 100 XP.");
        }
    }

    private static string NormalizeTitle(string title) => title.Trim();

    private static string? NormalizeDescription(string? description)
    {
        var normalized = description?.Trim();
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }
}
