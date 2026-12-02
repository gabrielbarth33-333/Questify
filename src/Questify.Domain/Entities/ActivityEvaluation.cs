using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed record ActivityEvaluationDraft(
    int RequestedWeight,
    int RequestedDifficulty,
    int AcceptedWeight,
    int AcceptedDifficulty,
    bool WasAdjusted,
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion,
    string InputHash,
    int XpRewardCalculated);

public sealed class ActivityEvaluation
{
    private ActivityEvaluation()
    {
        Justification = string.Empty;
        Provider = string.Empty;
        ModelId = string.Empty;
        CriteriaVersion = string.Empty;
        InputHash = string.Empty;
        CreatedAt = DateTime.UnixEpoch;
    }

    public Guid Id { get; private set; }

    public int RequestedWeight { get; private set; }

    public int RequestedDifficulty { get; private set; }

    public int AcceptedWeight { get; private set; }

    public int AcceptedDifficulty { get; private set; }

    public bool WasAdjusted { get; private set; }

    public string Justification { get; private set; }

    public decimal? Confidence { get; private set; }

    public string Provider { get; private set; }

    public string ModelId { get; private set; }

    public string CriteriaVersion { get; private set; }

    public string InputHash { get; private set; }

    public int XpRewardCalculated { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static ActivityEvaluation Create(ActivityEvaluationDraft draft, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ValidateDraft(draft);
        return new ActivityEvaluation
        {
            Id = Guid.NewGuid(),
            RequestedWeight = draft.RequestedWeight,
            RequestedDifficulty = draft.RequestedDifficulty,
            AcceptedWeight = draft.AcceptedWeight,
            AcceptedDifficulty = draft.AcceptedDifficulty,
            WasAdjusted = draft.WasAdjusted,
            Justification = draft.Justification.Trim(),
            Confidence = draft.Confidence,
            Provider = draft.Provider.Trim(),
            ModelId = draft.ModelId.Trim(),
            CriteriaVersion = draft.CriteriaVersion.Trim(),
            InputHash = draft.InputHash,
            XpRewardCalculated = draft.XpRewardCalculated,
            CreatedAt = now.UtcDateTime
        };
    }

    private static void ValidateDraft(ActivityEvaluationDraft draft)
    {
        ValidateRating(draft.RequestedWeight, nameof(draft.RequestedWeight));
        ValidateRating(draft.RequestedDifficulty, nameof(draft.RequestedDifficulty));
        ValidateRating(draft.AcceptedWeight, nameof(draft.AcceptedWeight));
        ValidateRating(draft.AcceptedDifficulty, nameof(draft.AcceptedDifficulty));

        if (string.IsNullOrWhiteSpace(draft.Justification) || draft.Justification.Trim().Length > 500)
        {
            throw new ArgumentException("A justificativa é obrigatória e deve ter no máximo 500 caracteres.",
                nameof(draft));
        }

        if (draft.Confidence is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(draft), "A confiança deve estar entre 0 e 1.");
        }

        ValidateRequired(draft.Provider, nameof(draft.Provider));
        ValidateRequired(draft.ModelId, nameof(draft.ModelId));
        ValidateRequired(draft.CriteriaVersion, nameof(draft.CriteriaVersion));

        if (string.IsNullOrEmpty(draft.InputHash) || draft.InputHash.Length != 64 || draft.InputHash.Any(static character =>
                !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("O hash deve conter exatamente 64 caracteres hexadecimais.", nameof(draft));
        }

        if (draft.XpRewardCalculated is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(draft), "A recompensa calculada deve estar entre 1 e 100 XP.");
        }
    }

    private static void ValidateRating(int value, string parameterName)
    {
        if (value is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "O valor deve estar entre 1 e 5.");
        }
    }

    private static void ValidateRequired(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("O campo é obrigatório.", parameterName);
        }
    }
}
