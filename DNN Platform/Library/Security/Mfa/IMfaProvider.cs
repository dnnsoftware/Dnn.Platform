// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Entities.Users;

/// <summary>
/// A method of multi-factor authentication, such as an authenticator app, email or SMS.
/// Register an implementation as a service in an <c>IDnnStartup</c> to make it available in the site settings.
/// </summary>
/// <remarks>The attempts, the lockout, the one-time use of codes and the recovery codes are handled by <see cref="IMfaController"/>.</remarks>
public interface IMfaProvider
{
    /// <summary>Gets the unique name, which is stored in the site settings and with the enrollment of users (at most 50 characters).</summary>
    string Name { get; }

    /// <summary>Gets the localized name to show to administrators.</summary>
    /// <returns>The display name.</returns>
    string GetDisplayName();

    /// <summary>Gets the localized instructions (HTML) to show to a user who has to enter a code.</summary>
    /// <param name="isSetup"><see langword="true"/> if the user has to set up the method first.</param>
    /// <returns>The instructions.</returns>
    string GetInstructions(bool isSetup);

    /// <summary>Creates what a user needs to set up the method.</summary>
    /// <param name="user">The user.</param>
    /// <param name="portalSettings">The site.</param>
    /// <returns>The setup.</returns>
    MfaSetup CreateSetup(UserInfo user, IPortalSettings portalSettings);

    /// <summary>Sends a code to a user, for methods that do so.</summary>
    /// <param name="user">The user.</param>
    /// <param name="portalSettings">The site.</param>
    /// <param name="secret">The <see cref="MfaSetup.Secret"/> of the user.</param>
    /// <returns>
    /// The state <see cref="VerifyCode"/> needs to check the code, or <see langword="null"/>.
    /// It is encrypted before it leaves the server. Throw an exception if the code can't be sent.
    /// </returns>
    string SendCode(UserInfo user, IPortalSettings portalSettings, string secret);

    /// <summary>Checks a code.</summary>
    /// <param name="user">The user.</param>
    /// <param name="secret">The <see cref="MfaSetup.Secret"/> of the user.</param>
    /// <param name="state">The result of <see cref="SendCode"/>, or <see langword="null"/>.</param>
    /// <param name="code">The code the user entered, without spaces.</param>
    /// <returns>
    /// <see langword="null"/> if the code is wrong or expired, otherwise a positive number that is higher for newer codes,
    /// such as a time. A code is accepted only if its number is higher than that of the last accepted code.
    /// </returns>
    long? VerifyCode(UserInfo user, string secret, string state, string code);
}
