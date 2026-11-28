using Questify.Application.Abstractions;
using System.Globalization;
using System.Security.Cryptography;

namespace Questify.Infrastructure.Authentication;

public sealed class PasswordHasher : IPasswordHasher
{
    private const string Version = "v1";
    private const int Iterations = 600_000;
    private const int MinIterations = Iterations;
    private const int MaxIterations = 1_000_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        Span<byte> salt = stackalloc byte[SaltSize];
        RandomNumberGenerator.Fill(salt);

        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"{Version}.{Iterations.ToString(CultureInfo.InvariantCulture)}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string encodedHash)
    {
        if (password is null || string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        if (!TryParseEncodedHash(encodedHash, out var parsedHash))
        {
            return false;
        }

        var computedHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            parsedHash.Salt,
            parsedHash.Iterations,
            HashAlgorithmName.SHA256,
            parsedHash.Hash.Length);

        return CryptographicOperations.FixedTimeEquals(computedHash, parsedHash.Hash);
    }

    private static bool TryParseEncodedHash(string encodedHash, out ParsedHash parsedHash)
    {
        parsedHash = default;

        var parts = encodedHash.Split('.', StringSplitOptions.None);
        if (parts.Length != 4 || !string.Equals(parts[0], Version, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations < MinIterations
            || iterations > MaxIterations)
        {
            return false;
        }

        if (!TryDecodeBase64(parts[2], SaltSize, out var salt) || !TryDecodeBase64(parts[3], HashSize, out var hash))
        {
            return false;
        }

        parsedHash = new ParsedHash(iterations, salt, hash);
        return true;
    }

    private static bool TryDecodeBase64(string value, int expectedLength, out byte[] decoded)
    {
        try
        {
            decoded = Convert.FromBase64String(value);
            return decoded.Length == expectedLength;
        }
        catch (FormatException)
        {
            decoded = [];
            return false;
        }
    }

    private readonly record struct ParsedHash(int Iterations, byte[] Salt, byte[] Hash);
}
