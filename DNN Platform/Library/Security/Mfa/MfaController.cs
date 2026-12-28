// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Security;

using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Data;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Services.Exceptions;

using OtpNet;

/// <inheritdoc />
/// <param name="providers">The available methods.</param>
/// <param name="portalController">The portal controller.</param>
/// <param name="dataProvider">The data provider.</param>
public class MfaController(IEnumerable<IMfaProvider> providers, IPortalController portalController, DataProvider dataProvider) : IMfaController
{
    /// <summary>The name of the site setting with the name of the method, which is empty if the site does not require one.</summary>
    public const string ProviderSetting = "Security_MfaProvider";

    /// <summary>The name of the site setting for <see cref="GetMaxFailures"/>.</summary>
    public const string MaxFailuresSetting = "Security_MfaMaxFailures";

    /// <summary>The name of the site setting for <see cref="GetLockoutMinutes"/>.</summary>
    public const string LockoutMinutesSetting = "Security_MfaLockoutMinutes";

    private const int DefaultMaxFailures = 5;
    private const int DefaultLockoutMinutes = 15;
    private const int RecoveryCodeLength = 16;

    /// <inheritdoc />
    public IReadOnlyCollection<IMfaProvider> Providers { get; } = providers.ToList();

    /// <inheritdoc />
    public IMfaProvider GetProvider(int portalId)
    {
        var name = this.GetSetting(portalId, ProviderSetting);
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        // When the extension of the selected method was uninstalled, keep on requiring a second factor.
        return this.FindProvider(name) ?? this.FindProvider(TotpMfaProvider.ProviderName);
    }

    /// <inheritdoc />
    public int GetMaxFailures(int portalId) => this.GetPositiveSetting(portalId, MaxFailuresSetting, DefaultMaxFailures);

    /// <inheritdoc />
    public int GetLockoutMinutes(int portalId) => this.GetPositiveSetting(portalId, LockoutMinutesSetting, DefaultLockoutMinutes);

    /// <inheritdoc />
    public bool IsEnrolled(int userId, int portalId)
    {
        var provider = this.GetProvider(portalId);
        return provider != null && this.GetEnrollment(userId, provider)?.IsConfirmed == true;
    }

    /// <inheritdoc />
    public MfaChallenge Start(UserInfo user, IPortalSettings portalSettings)
    {
        var provider = this.GetProvider(portalSettings.PortalId)
            ?? throw new InvalidOperationException("The site does not require multi-factor authentication.");
        var enrollment = this.GetEnrollment(user.UserID, provider);
        MfaSetup setup = null;
        string secret;
        if (enrollment?.IsConfirmed == true)
        {
            // Not readable if the machine key changed: then only a recovery code or a reset helps.
            secret = TryUnprotect(enrollment.Secret, user.UserID, provider, "secret");
        }
        else
        {
            // Always create a new secret, because someone else may have seen the one of an earlier setup.
            setup = provider.CreateSetup(user, portalSettings);
            secret = setup.Secret;
            dataProvider.SaveUserMfaSetup(user.UserID, provider.Name, Protect(secret, user.UserID, provider, "secret"));
        }

        if (enrollment?.LockedUntil > DateTime.UtcNow || secret == null)
        {
            return new MfaChallenge { Setup = setup, };
        }

        try
        {
            var state = provider.SendCode(user, portalSettings, secret);
            return new MfaChallenge { Setup = setup, Token = state == null ? null : Protect(state, user.UserID, provider, "state"), };
        }
        catch (Exception exc)
        {
            // Users who are enrolled can still enter their recovery code.
            Exceptions.LogException(exc);
            return new MfaChallenge { Setup = setup, SendFailed = true, };
        }
    }

    /// <inheritdoc />
    public MfaVerifyResult Verify(UserInfo user, int portalId, string token, string code)
    {
        var provider = this.GetProvider(portalId);
        var enrollment = provider == null ? null : this.GetEnrollment(user.UserID, provider);
        if (enrollment == null)
        {
            return new MfaVerifyResult(MfaVerifyStatus.Invalid);
        }

        // Count the attempt before checking the code, so that parallel requests can't get more attempts.
        if (!dataProvider.AddUserMfaAttempt(user.UserID, provider.Name, this.GetMaxFailures(portalId), this.GetLockoutMinutes(portalId)))
        {
            return new MfaVerifyResult(MfaVerifyStatus.LockedOut);
        }

        code = Regex.Replace(code ?? string.Empty, @"\s", string.Empty);
        var recoveryCode = code.Replace("-", string.Empty).ToUpperInvariant();
        if (enrollment.IsConfirmed
            && recoveryCode.Length == RecoveryCodeLength
            && dataProvider.UseUserMfaRecoveryCode(user.UserID, provider.Name, Hash(user.UserID, recoveryCode)))
        {
            return new MfaVerifyResult(MfaVerifyStatus.Recovered);
        }

        var secret = TryUnprotect(enrollment.Secret, user.UserID, provider, "secret");
        var stamp = secret == null ? null : provider.VerifyCode(user, secret, TryUnprotect(token, user.UserID, provider, "state"), code);
        if (stamp == null)
        {
            return new MfaVerifyResult(MfaVerifyStatus.Invalid);
        }

        var newRecoveryCode = enrollment.IsConfirmed ? null : Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(RecoveryCodeLength * 5 / 8));
        var newHash = newRecoveryCode == null ? null : Hash(user.UserID, newRecoveryCode);
        return dataProvider.UseUserMfaCode(user.UserID, provider.Name, enrollment.Secret, stamp.Value, newHash)
            ? new MfaVerifyResult(MfaVerifyStatus.Verified, newRecoveryCode == null ? null : Regex.Replace(newRecoveryCode, ".{4}(?!$)", "$0-"))
            : new MfaVerifyResult(MfaVerifyStatus.Invalid);
    }

    /// <inheritdoc />
    public void Reset(int userId) => dataProvider.DeleteUserMfa(userId);

    private static string Hash(int userId, string recoveryCode)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(userId.ToString(CultureInfo.InvariantCulture) + ":" + recoveryCode)));
    }

    private static string Protect(string value, int userId, IMfaProvider provider, string purpose)
        => Convert.ToBase64String(MachineKey.Protect(Encoding.UTF8.GetBytes(value), Purposes(userId, provider, purpose)));

    private static string TryUnprotect(string value, int userId, IMfaProvider provider, string purpose)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(MachineKey.Unprotect(Convert.FromBase64String(value), Purposes(userId, provider, purpose)));
        }
        catch (Exception exc) when (exc is CryptographicException or FormatException)
        {
            Exceptions.LogException(exc);
            return null;
        }
    }

    private static string[] Purposes(int userId, IMfaProvider provider, string purpose)
        => ["DotNetNuke.Security.Mfa", provider.Name, userId.ToString(CultureInfo.InvariantCulture), purpose,];

    private IMfaProvider FindProvider(string name)
        => this.Providers.FirstOrDefault(provider => string.Equals(provider.Name, name, StringComparison.OrdinalIgnoreCase));

    private string GetSetting(int portalId, string name)
        => portalController.GetPortalSettings(portalId).TryGetValue(name, out var value) ? value : null;

    private int GetPositiveSetting(int portalId, string name, int defaultValue)
        => int.TryParse(this.GetSetting(portalId, name), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : defaultValue;

    private Enrollment GetEnrollment(int userId, IMfaProvider provider)
    {
        using var reader = dataProvider.GetUserMfa(userId, provider.Name);
        return reader.Read()
            ? new Enrollment((string)reader["Secret"], (bool)reader["IsConfirmed"], reader["LockedUntil"] as DateTime?)
            : null;
    }

    private sealed class Enrollment(string secret, bool isConfirmed, DateTime? lockedUntil)
    {
        public string Secret { get; } = secret;

        public bool IsConfirmed { get; } = isConfirmed;

        public DateTime? LockedUntil { get; } = lockedUntil;
    }
}
