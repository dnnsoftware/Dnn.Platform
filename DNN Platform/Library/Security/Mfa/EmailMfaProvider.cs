// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

using System;
using System.Collections;
using System.Globalization;
using System.Security.Cryptography;

using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Services.Localization;
using DotNetNuke.Services.Mail;

/// <summary>Multi-factor authentication with a code that is sent to the email address of the user.</summary>
public class EmailMfaProvider : IMfaProvider
{
    /// <summary>The name of this method.</summary>
    public const string ProviderName = "Email";

    private const int ValidMinutes = 10;

    /// <inheritdoc />
    public string Name => ProviderName;

    /// <inheritdoc />
    public string GetDisplayName() => Localization.GetString("MfaEmail", Localization.GlobalResourceFile);

    /// <inheritdoc />
    public string GetInstructions(bool isSetup) => Localization.GetString("MfaEmailCode", Localization.GlobalResourceFile);

    /// <inheritdoc />
    public MfaSetup CreateSetup(UserInfo user, IPortalSettings portalSettings) => new MfaSetup();

    /// <inheritdoc />
    public string SendCode(UserInfo user, IPortalSettings portalSettings, string secret)
    {
        var bytes = new byte[8];
        using (var random = RandomNumberGenerator.Create())
        {
            random.GetBytes(bytes);
        }

        var code = (BitConverter.ToUInt64(bytes, 0) % 1000000).ToString("D6", CultureInfo.InvariantCulture);
        this.SendEmail(user, portalSettings, code);
        return DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + code;
    }

    /// <inheritdoc />
    public long? VerifyCode(UserInfo user, string secret, string state, string code)
    {
        var parts = state?.Split(':');
        if (parts?.Length != 2 || parts[1] != code)
        {
            return null;
        }

        var sent = long.Parse(parts[0], CultureInfo.InvariantCulture);
        return DateTime.UtcNow.Ticks - sent <= TimeSpan.TicksPerMinute * ValidMinutes ? sent : null;
    }

    /// <summary>Sends the email.</summary>
    /// <param name="user">The user.</param>
    /// <param name="portalSettings">The site.</param>
    /// <param name="code">The code.</param>
    protected virtual void SendEmail(UserInfo user, IPortalSettings portalSettings, string code)
    {
        var settings = portalSettings as PortalSettings ?? new PortalSettings(portalSettings.PortalId);

        // The name is a custom token, because [User:DisplayName] fails when nobody is logged in.
        var custom = new ArrayList { code, ValidMinutes.ToString(CultureInfo.InvariantCulture), user.DisplayName, };
        var error = Mail.SendEmail(
            settings.Email,
            settings.Email,
            user.Email,
            GetMessage("EMAIL_MFA_CODE_SUBJECT"),
            GetMessage("EMAIL_MFA_CODE_BODY"),
            Array.Empty<MailAttachment>());
        if (!string.IsNullOrEmpty(error))
        {
            throw new InvalidOperationException("The email with the code could not be sent: " + error);
        }

        string GetMessage(string name)
            => Localization.GetSystemMessage(user.Profile.PreferredLocale, settings, name, user, Localization.GlobalResourceFile, custom);
    }
}
