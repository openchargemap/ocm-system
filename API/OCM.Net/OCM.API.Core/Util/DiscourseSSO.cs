using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OCM.Core.Util
{
    /// <summary>
    /// Signed login responses for the Discourse community forum
    /// https://meta.discourse.org/t/official-single-sign-on-for-discourse-sso/13045
    /// </summary>
    public static class DiscourseSSO
    {
        public static string ComputeSignature(string secret, string payload)
        {
            using (var hashAlg = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
            {
                return Convert.ToHexString(hashAlg.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
            }
        }

        /// <summary>
        /// Create the sso and sig query string parameters which sign the user in to Discourse
        /// </summary>
        public static string CreateSignedQuery(string secret, string nonce, int userId, string emailAddress, string username)
        {
            // Email and username are chosen by the user, and Discourse trusts every field we sign (including
            // admin and moderator), so each value must be encoded or a user could add fields of their own.
            var fields = new Dictionary<string, string>
            {
                ["nonce"] = nonce,
                ["email"] = emailAddress,
                ["require_activation"] = "true",
                ["external_id"] = userId.ToString(),
                ["username"] = username
            };

            var payload = string.Join("&", fields.Select(f => $"{f.Key}={Uri.EscapeDataString(f.Value ?? "")}"));
            var base64Payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));

            // Discourse checks the signature against the URL-decoded value, so sign before encoding
            return $"sso={Uri.EscapeDataString(base64Payload)}&sig={ComputeSignature(secret, base64Payload)}";
        }
    }
}
