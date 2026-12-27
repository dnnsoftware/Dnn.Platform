// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa
{
    using System;
    using System.Globalization;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>Time-based one-time passwords (RFC 6238: HMAC-SHA1, 6 digits, 30 seconds), as used by authenticator apps.</summary>
    internal static class Totp
    {
        private const int PeriodSeconds = 30;
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        /// <summary>Computes the code for a time step.</summary>
        /// <param name="secret">The shared secret.</param>
        /// <param name="step">The time step.</param>
        /// <returns>The six digit code.</returns>
        public static string ComputeCode(byte[] secret, long step)
        {
            var counter = BitConverter.GetBytes(step);
            Array.Reverse(counter);
#pragma warning disable CA5350 // HMAC-SHA1 is the only algorithm every authenticator app supports
            using var hmac = new HMACSHA1(secret);
#pragma warning restore CA5350
            var hash = hmac.ComputeHash(counter);
            var offset = hash[hash.Length - 1] & 0x0F;
            var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
            return (binary % 1000000).ToString("D6", CultureInfo.InvariantCulture);
        }

        /// <summary>Finds the time step a code belongs to, allowing one step of clock drift in both directions.</summary>
        /// <param name="secret">The shared secret.</param>
        /// <param name="code">The code entered by the user.</param>
        /// <param name="now">The current time.</param>
        /// <returns>The matching time step, or <see langword="null"/> if the code is not valid.</returns>
        public static long? FindStep(byte[] secret, string code, DateTimeOffset now)
        {
            var current = now.ToUnixTimeSeconds() / PeriodSeconds;
            for (var step = current - 1; step <= current + 1; step++)
            {
                if (ComputeCode(secret, step) == code)
                {
                    return step;
                }
            }

            return null;
        }

        /// <summary>Encodes a value as base 32 (RFC 4648) without padding.</summary>
        /// <param name="data">The value.</param>
        /// <returns>The encoded value.</returns>
        public static string ToBase32(byte[] data)
        {
            var result = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (var b in data)
            {
                buffer = ((buffer << 8) | b) & 0xFFFF;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    result.Append(Base32Alphabet[(buffer >> bits) & 31]);
                }
            }

            if (bits > 0)
            {
                result.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
            }

            return result.ToString();
        }
    }
}
