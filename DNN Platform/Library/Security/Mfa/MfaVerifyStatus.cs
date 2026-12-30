// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

/// <summary>The status after checking a code.</summary>
public enum MfaVerifyStatus
{
    /// <summary>The code is wrong, expired or already used.</summary>
    Invalid = 0,

    /// <summary>The code is right.</summary>
    Verified = 1,

    /// <summary>The recovery code is right. The enrollment is removed, so the user must set up the method again.</summary>
    Recovered = 2,

    /// <summary>There were too many wrong codes, so no code is accepted for some time.</summary>
    LockedOut = 3,
}
