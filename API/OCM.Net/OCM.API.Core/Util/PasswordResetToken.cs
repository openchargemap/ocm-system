using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OCM.Core.Util
{
    /// <summary>
    /// Creates and checks the token in a password reset link. The token is signed rather than stored. It expires, and it includes the current
    /// password and session of the user in the signature so that it stops working once either has changed.
    /// </summary>
    public static class PasswordResetToken
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

        public static string Create(byte[] key, int userId, string passwordHash, string sessionToken, DateTimeOffset now)
        {
            var expires = now.Add(Lifetime).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

            return expires + "." + Convert.ToHexString(GetSignature(key, userId, passwordHash, sessionToken, expires));
        }

        public static bool IsValid(byte[] key, string token, int userId, string passwordHash, string sessionToken, DateTimeOffset now)
        {
            var parts = token?.Trim().Split('.');

            if (parts == null || parts.Length != 2) return false;
            if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var expires) || expires < now.ToUnixTimeSeconds()) return false;

            var expected = Convert.ToHexString(GetSignature(key, userId, passwordHash, sessionToken, parts[0]));

            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(parts[1]));
        }

        private static byte[] GetSignature(byte[] key, int userId, string passwordHash, string sessionToken, string expires)
        {
            var content = string.Join("\n", "password-reset", userId.ToString(CultureInfo.InvariantCulture), expires, passwordHash, sessionToken);

            return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(content));
        }
    }
}
