// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa
{
    using System;
    using System.Data;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Web.Security;

    using DotNetNuke.Data;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Services.Exceptions;

    /// <summary>Multi-factor authentication of users with an authenticator app.</summary>
    public static class MfaController
    {
        /// <summary>The name of the site setting that requires multi-factor authentication at login.</summary>
        public const string EnabledSetting = "Security_MfaLogin";

        /// <summary>The number of minutes no code is accepted after too many wrong codes.</summary>
        public const int LockoutMinutes = 15;

        private const int MaxFailures = 5;
        private const string Table = "{databaseOwner}[{objectQualifier}UserMfa]";
        private const string RowCount = "; SELECT CAST(ROWCOUNT_BIG() AS INT)";

        /// <summary>Gets a value indicating whether a site requires multi-factor authentication at login.</summary>
        /// <param name="portalController">The portal controller.</param>
        /// <param name="portalId">The portal ID.</param>
        /// <returns><see langword="true"/> if it is required, otherwise <see langword="false"/>.</returns>
        public static bool IsEnabled(IPortalController portalController, int portalId)
            => portalController.GetPortalSettings(portalId).TryGetValue(EnabledSetting, out var value)
                && bool.TryParse(value, out var enabled)
                && enabled;

        /// <summary>Gets a value indicating whether a user has set up an authenticator app.</summary>
        /// <param name="userId">The user ID.</param>
        /// <returns><see langword="true"/> if the user is enrolled, otherwise <see langword="false"/>.</returns>
        public static bool IsEnrolled(int userId)
            => ExecuteCount("SELECT COUNT(*) FROM " + Table + " WHERE UserID = @0", userId) > 0;

        /// <summary>Creates a secret for a user to enroll with. Nothing is stored until <see cref="Enroll"/>.</summary>
        /// <param name="userId">The user ID.</param>
        /// <returns>The encrypted secret.</returns>
        public static string CreateSecret(int userId)
            => Convert.ToBase64String(MachineKey.Protect(RandomBytes(20), Purposes(userId)));

        /// <summary>Gets the key a user can type in an authenticator app.</summary>
        /// <param name="userId">The user ID.</param>
        /// <param name="protectedSecret">The encrypted secret.</param>
        /// <returns>The key.</returns>
        public static string GetKey(int userId, string protectedSecret)
            => Totp.ToBase32(Unprotect(userId, protectedSecret));

        /// <summary>Gets the URI to show as QR code to an authenticator app.</summary>
        /// <param name="issuer">The name of the site.</param>
        /// <param name="account">The name of the account.</param>
        /// <param name="key">The key.</param>
        /// <returns>The URI.</returns>
        public static string GetSetupUri(string issuer, string account, string key)
            => $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}?secret={key}&issuer={Uri.EscapeDataString(issuer)}";

        /// <summary>Enrolls a user, once a code proves that the authenticator app is set up.</summary>
        /// <param name="userId">The user ID.</param>
        /// <param name="protectedSecret">The encrypted secret.</param>
        /// <param name="code">The code from the authenticator app.</param>
        /// <returns>The recovery code, or <see langword="null"/> if the code is wrong or the user is already enrolled.</returns>
        public static string Enroll(int userId, string protectedSecret, string code)
        {
            var step = Totp.FindStep(Unprotect(userId, protectedSecret), Normalize(code), DateTimeOffset.UtcNow);
            if (step == null)
            {
                return null;
            }

            var recoveryCode = Totp.ToBase32(RandomBytes(10));
            var inserted = ExecuteCount(
                "INSERT INTO " + Table + " (UserID, Secret, RecoveryCodeHash, LastUsedStep) SELECT @0, @1, @2, @3 WHERE NOT EXISTS (SELECT 1 FROM " + Table + " WHERE UserID = @0)" + RowCount,
                userId,
                protectedSecret,
                Hash(userId, recoveryCode),
                step.Value);
            return inserted == 1 ? string.Join("-", Enumerable.Range(0, 4).Select(i => recoveryCode.Substring(i * 4, 4))) : null;
        }

        /// <summary>Checks a code from the authenticator app, or a recovery code.</summary>
        /// <param name="userId">The user ID.</param>
        /// <param name="code">The code.</param>
        /// <returns>The result.</returns>
        public static MfaVerifyResult Verify(int userId, string code)
        {
            // Count the attempt before checking the code, so that parallel requests can't get more attempts.
            var allowed = ExecuteCount(
                "UPDATE " + Table + " SET FailedCount = CASE WHEN LockedUntil IS NULL THEN FailedCount + 1 ELSE 1 END, "
                + "LockedUntil = CASE WHEN LockedUntil IS NULL AND FailedCount + 1 >= @1 THEN DATEADD(MINUTE, @2, GETUTCDATE()) END "
                + "WHERE UserID = @0 AND (LockedUntil IS NULL OR LockedUntil <= GETUTCDATE())" + RowCount,
                userId,
                MaxFailures,
                LockoutMinutes);
            if (allowed == 0)
            {
                return MfaVerifyResult.LockedOut;
            }

            code = Normalize(code);
            if (code.Length != 6)
            {
                var recovered = ExecuteCount("DELETE FROM " + Table + " WHERE UserID = @0 AND RecoveryCodeHash = @1" + RowCount, userId, Hash(userId, code));
                return recovered == 1 ? MfaVerifyResult.Recovered : MfaVerifyResult.Invalid;
            }

            string protectedSecret;
            using (var context = DataContext.Instance())
            {
                protectedSecret = context.ExecuteScalar<string>(CommandType.Text, "SELECT Secret FROM " + Table + " WHERE UserID = @0", userId);
            }

            long? step = null;
            try
            {
                step = protectedSecret == null ? null : Totp.FindStep(Unprotect(userId, protectedSecret), code, DateTimeOffset.UtcNow);
            }
            catch (CryptographicException exc)
            {
                // The machine key changed: only a recovery code or a reset helps.
                Exceptions.LogException(exc);
            }

            if (step == null)
            {
                return MfaVerifyResult.Invalid;
            }

            // A code can be used only once.
            var used = ExecuteCount("UPDATE " + Table + " SET LastUsedStep = @1, FailedCount = 0, LockedUntil = NULL WHERE UserID = @0 AND LastUsedStep < @1" + RowCount, userId, step.Value);
            return used == 1 ? MfaVerifyResult.Verified : MfaVerifyResult.Invalid;
        }

        /// <summary>Removes the enrollment of a user, who must then enroll again at the next login.</summary>
        /// <param name="userId">The user ID.</param>
        public static void Reset(int userId)
        {
            using var context = DataContext.Instance();
            context.Execute(CommandType.Text, "DELETE FROM " + Table + " WHERE UserID = @0", userId);
        }

        private static int ExecuteCount(string sql, params object[] args)
        {
            using var context = DataContext.Instance();
            return context.ExecuteScalar<int>(CommandType.Text, sql, args);
        }

        private static string Normalize(string code)
            => (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();

        private static string Hash(int userId, string recoveryCode)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(userId.ToString(CultureInfo.InvariantCulture) + ":" + recoveryCode)));
        }

        private static byte[] RandomBytes(int count)
        {
            var bytes = new byte[count];
            using var random = RandomNumberGenerator.Create();
            random.GetBytes(bytes);
            return bytes;
        }

        private static byte[] Unprotect(int userId, string protectedSecret)
            => MachineKey.Unprotect(Convert.FromBase64String(protectedSecret), Purposes(userId));

        private static string[] Purposes(int userId)
            => new[] { "DotNetNuke.Security.Mfa", userId.ToString(CultureInfo.InvariantCulture), };
    }
}
