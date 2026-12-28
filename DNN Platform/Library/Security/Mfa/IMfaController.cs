// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

using System.Collections.Generic;

using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Entities.Users;

/// <summary>Multi-factor authentication of users, with the method that is selected for the site.</summary>
public interface IMfaController
{
    /// <summary>Gets the available methods.</summary>
    IReadOnlyCollection<IMfaProvider> Providers { get; }

    /// <summary>Gets the method users of a site must use at login.</summary>
    /// <param name="portalId">The portal ID.</param>
    /// <returns>The method, or <see langword="null"/> if the site does not require multi-factor authentication.</returns>
    IMfaProvider GetProvider(int portalId);

    /// <summary>Gets the number of wrong codes after which a user is locked out.</summary>
    /// <param name="portalId">The portal ID.</param>
    /// <returns>The number of codes.</returns>
    int GetMaxFailures(int portalId);

    /// <summary>Gets the number of minutes a user is locked out.</summary>
    /// <param name="portalId">The portal ID.</param>
    /// <returns>The number of minutes.</returns>
    int GetLockoutMinutes(int portalId);

    /// <summary>Gets a value indicating whether a user has set up the method of a site.</summary>
    /// <param name="userId">The user ID.</param>
    /// <param name="portalId">The portal ID.</param>
    /// <returns><see langword="true"/> if the setup is completed, otherwise <see langword="false"/>.</returns>
    bool IsEnrolled(int userId, int portalId);

    /// <summary>Starts the setup if the user has not completed it, and sends a code if the method does so.</summary>
    /// <param name="user">The user, whose credentials must already have been accepted.</param>
    /// <param name="portalSettings">The site, which must require multi-factor authentication.</param>
    /// <returns>The challenge.</returns>
    MfaChallenge Start(UserInfo user, IPortalSettings portalSettings);

    /// <summary>Checks a code, or a recovery code.</summary>
    /// <param name="user">The user, whose credentials must already have been accepted.</param>
    /// <param name="portalId">The portal ID.</param>
    /// <param name="token">The <see cref="MfaChallenge.Token"/>.</param>
    /// <param name="code">The code.</param>
    /// <returns>The result.</returns>
    MfaVerifyResult Verify(UserInfo user, int portalId, string token, string code);

    /// <summary>Removes all enrollments of a user, who must then set up the method again at the next login.</summary>
    /// <param name="userId">The user ID.</param>
    void Reset(int userId);
}
