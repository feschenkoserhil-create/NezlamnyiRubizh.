using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>Verifies short-lived account JWTs on the authoritative dedicated server.</summary>
    public static class OnlineAccountToken
    {
        [Serializable] private sealed class Header { public string alg; public string typ; }
        [Serializable] private sealed class Claims
        {
            public string iss;
            public string aud;
            public string sub;
            public string provider;
            public long exp;
        }

        public static bool Validate(byte[] payload, out string accountId, out string reason)
        {
            accountId = string.Empty;
            reason = "Потрібна авторизація. Увійдіть у свій акаунт.";
            if (payload == null || payload.Length == 0 || payload.Length > 4096) return false;

            string token;
            try { token = Encoding.UTF8.GetString(payload); }
            catch { return false; }
            string[] parts = token.Split('.');
            if (parts.Length != 3 || parts[0].Length > 512 || parts[1].Length > 2048 || parts[2].Length > 128)
                return false;

            string secret = Environment.GetEnvironmentVariable("NR_AUTH_JWT_SECRET");
            if (string.IsNullOrEmpty(secret) || secret.Length < 32)
            {
                reason = "Сервер авторизації тимчасово недоступний.";
                return false;
            }

            try
            {
                string input = parts[0] + "." + parts[1];
                byte[] expected;
                using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
                    expected = hmac.ComputeHash(Encoding.ASCII.GetBytes(input));
                byte[] supplied = DecodeBase64Url(parts[2]);
                if (!FixedTimeEquals(expected, supplied)) return false;

                Header header = JsonUtility.FromJson<Header>(Encoding.UTF8.GetString(DecodeBase64Url(parts[0])));
                Claims claims = JsonUtility.FromJson<Claims>(Encoding.UTF8.GetString(DecodeBase64Url(parts[1])));
                if (header == null || header.alg != "HS256" || claims == null ||
                    claims.iss != "nezlamnyi-rubizh-auth" || claims.aud != "nezlamnyi-rubizh-game" ||
                    string.IsNullOrWhiteSpace(claims.sub) || claims.sub.Length > 160 ||
                    claims.exp <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                    return false;

                accountId = claims.sub;
                reason = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[OnlineAuth] Rejected malformed account token: " + exception.GetType().Name);
                return false;
            }
        }

        private static byte[] DecodeBase64Url(string value)
        {
            string normalized = value.Replace('-', '+').Replace('_', '/');
            int remainder = normalized.Length % 4;
            if (remainder == 2) normalized += "==";
            else if (remainder == 3) normalized += "=";
            else if (remainder != 0) throw new FormatException("Invalid base64url");
            return Convert.FromBase64String(normalized);
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            int difference = 0;
            for (int i = 0; i < left.Length; i++) difference |= left[i] ^ right[i];
            return difference == 0;
        }
    }
}
