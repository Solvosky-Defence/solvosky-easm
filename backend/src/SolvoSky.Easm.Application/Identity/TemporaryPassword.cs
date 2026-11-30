using System.Security.Cryptography;

namespace SolvoSky.Easm.Application.Identity;

/// <summary>
/// Generates single-use temporary passwords for invitations (SEC-AUTH-04): 20 characters from a 56-character
/// alphabet without look-alikes (≈ 116 bits of entropy), using the OS cryptographic random generator.
/// </summary>
public static class TemporaryPassword
{
    public const int Length = 20;

    // No 0/O/o, 1/l/I to avoid typing mistakes.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    public static string Generate() => new(RandomNumberGenerator.GetItems<char>(Alphabet, Length));
}