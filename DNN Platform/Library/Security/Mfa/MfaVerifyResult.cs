// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa
{
    /// <summary>The result of checking a multi-factor authentication code.</summary>
    public enum MfaVerifyResult
    {
        /// <summary>The code is wrong, expired or already used.</summary>
        Invalid = 0,

        /// <summary>There were too many wrong codes, no code is accepted for a while.</summary>
        LockedOut = 1,

        /// <summary>The code from the authenticator app is right.</summary>
        Verified = 2,

        /// <summary>The recovery code is right. The enrollment was removed, the user must enroll again.</summary>
        Recovered = 3,
    }
}
