using System.Security.Cryptography;

namespace LilCalendar.Infrastructure;

/// <summary>Protects cached day snapshots with Windows Data Protection for the current user.</summary>
internal static class DataProtection
{
    private static readonly byte[] Entropy = "LilCalendar.DaySnapshot.v1"u8.ToArray();

    public static byte[] Protect(byte[] data) => ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);

    public static byte[] Unprotect(byte[] data) => ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser);
}
