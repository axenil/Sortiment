using System.Globalization;
using System.Security.Cryptography;

namespace Sortiment.Admin.Accounts;

/// <summary>
/// Hashes and verifies passwords with PBKDF2 and SHA-256 from the BCL. A hash is stored as
/// <c>pbkdf2-sha256$&lt;iterations&gt;$&lt;salt&gt;$&lt;hash&gt;</c>, with the salt and the hash in Base64, so the
/// number of iterations can be raised later without making older hashes unreadable.
/// </summary>
internal static class PasswordHash
{
    /// <summary>
    /// The number of iterations of new hashes, as OWASP recommends for PBKDF2 with SHA-256.
    /// </summary>
    public const int Iterations = 600_000;

    /// <summary>
    /// The fewest iterations that a stored hash may have.
    /// </summary>
    public const int MinimumIterations = 100_000;

    private const string Prefix = "pbkdf2-sha256";
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    /// <summary>
    /// Hashes a password with a new random salt.
    /// </summary>
    public static string Create(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, HashSize);
        return string.Join(
            '$',
            Prefix,
            Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    /// <summary>
    /// Checks whether a stored hash has the expected format.
    /// </summary>
    public static bool IsValid(string? hash) => TryParse(hash, out _, out _, out _);

    /// <summary>
    /// Checks a password against a stored hash in a time that does not depend on how much of the hash matches.
    /// </summary>
    /// <returns><see langword="true"/> if the password matches; <see langword="false"/> if it does not, or if the
    /// hash is not valid.</returns>
    public static bool Verify(string password, string hash)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (!TryParse(hash, out var iterations, out var salt, out var expected))
        {
            return false;
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static bool TryParse(string? hash, out int iterations, out byte[] salt, out byte[] expected)
    {
        iterations = 0;
        salt = [];
        expected = [];
        var parts = hash?.Split('$');
        if (parts is not [Prefix, var count, var saltText, var hashText]
            || !int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out iterations)
            || iterations < MinimumIterations)
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(saltText);
            expected = Convert.FromBase64String(hashText);
        }
        catch (FormatException)
        {
            return false;
        }

        return salt.Length >= SaltSize && expected.Length >= HashSize;
    }
}
