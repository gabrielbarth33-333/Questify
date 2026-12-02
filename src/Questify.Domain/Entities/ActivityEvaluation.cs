using Questify.Domain.ValueObjects;

namespace Questify.Domain.Entities;

public sealed record ActivityEvaluationValues(
    int RequestedWeight,
    int RequestedDifficulty,
    int AcceptedWeight,
    int AcceptedDifficulty,
    bool WasAdjusted);

public sealed record ActivityEvaluationMetadata(
    string Justification,
    decimal? Confidence,
    string Provider,
    string ModelId,
    string CriteriaVersion);

public sealed record ActivityEvaluationResult(string InputHash, int XpRewardCalculated);

public sealed class ActivityEvaluationDraft
{
    public ActivityEvaluationDraft(
        ActivityEvaluationValues values,
        ActivityEvaluationMetadata metadata,
        ActivityEvaluationResult result)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(result);
        Values = values;
        Metadata = metadata;
        Result = result;
    }

    public ActivityEvaluationValues Values { get; }

    public ActivityEvaluationMetadata Metadata { get; }

    public ActivityEvaluationResult Result { get; }

    public int RequestedWeight => Values.RequestedWeight;

    public int RequestedDifficulty => Values.RequestedDifficulty;

    public int AcceptedWeight => Values.AcceptedWeight;

    public int AcceptedDifficulty => Values.AcceptedDifficulty;

    public bool WasAdjusted => Values.WasAdjusted;

    public string Justification => Metadata.Justification;

    public decimal? Confidence => Metadata.Confidence;

    public string Provider => Metadata.Provider;

    public string ModelId => Metadata.ModelId;

    public string CriteriaVersion => Metadata.CriteriaVersion;

    public string InputHash => Result.InputHash;

    public int XpRewardCalculated => Result.XpRewardCalculated;
}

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

        if (!IsCanonicalInputHash(draft.InputHash))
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

    private static bool IsCanonicalInputHash(string inputHash) =>
        !string.IsNullOrEmpty(inputHash)
        && inputHash.Length == 64
        && inputHash.All(static character =>
            (character >= '0' && character <= '9') || (character >= 'a' && character <= 'f'));
}
