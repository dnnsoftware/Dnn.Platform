// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Services.Localization;

using OtpNet;

/// <summary>Multi-factor authentication with a time-based code (RFC 6238) from an authenticator app.</summary>
public class TotpMfaProvider : IMfaProvider
{
    /// <summary>The name of this method.</summary>
    public const string ProviderName = "Totp";

    // Also accept the previous and the next code, for clocks that differ a bit.
    private static readonly VerificationWindow Window = new VerificationWindow(previous: 1, future: 1);

    /// <inheritdoc />
    public string Name => ProviderName;

    /// <inheritdoc />
    public string GetDisplayName() => Localization.GetString("MfaTotp", Localization.GlobalResourceFile);

    /// <inheritdoc />
    public string GetInstructions(bool isSetup) => Localization.GetString(isSetup ? "MfaTotpSetup" : "MfaTotpCode", Localization.GlobalResourceFile);

    /// <inheritdoc />
    public MfaSetup CreateSetup(UserInfo user, IPortalSettings portalSettings)
    {
        var secret = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
        return new MfaSetup(secret, new OtpUri(OtpType.Totp, secret, user.Username, portalSettings.PortalName).ToString(), secret);
    }

    /// <inheritdoc />
    public string SendCode(UserInfo user, IPortalSettings portalSettings, string secret) => null;

    /// <inheritdoc />
    public long? VerifyCode(UserInfo user, string secret, string state, string code)
        => new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(code, out var step, Window) ? step : null;
}
