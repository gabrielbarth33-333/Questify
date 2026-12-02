using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Questify.Domain.ValueObjects;

namespace Questify.Domain.Services;

public readonly record struct ActivityInputHashData(
    string Title,
    string? Description,
    ActivityCategory Category,
    int? Duration,
    int RequestedWeight,
    int RequestedDifficulty,
    string CriteriaVersion);

public static class ActivityInputHashCalculator
{
    public static string Calculate(ActivityInputHashData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            Enum.IsDefined(data.Category),
            true,
            nameof(data.Category));

        var input = string.Join(
            '\n',
            data.Title.Trim(),
            data.Description?.Trim() ?? string.Empty,
            Enum.GetName(data.Category),
            data.Duration?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            data.RequestedWeight.ToString(CultureInfo.InvariantCulture),
            data.RequestedDifficulty.ToString(CultureInfo.InvariantCulture),
            data.CriteriaVersion.Trim());
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));

        var uppercaseHex = Convert.ToHexString(hash);
        return string.Create(
            uppercaseHex.Length,
            uppercaseHex,
            static (destination, source) =>
            {
                for (var index = 0; index < source.Length; index++)
                {
                    var character = source[index];
                    destination[index] = character is >= 'A' and <= 'F'
                        ? (char)(character + ('a' - 'A'))
                        : character;
                }
            });
    }
}
