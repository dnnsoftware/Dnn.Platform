// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

/// <summary>The result of checking a code.</summary>
/// <param name="status">The status.</param>
/// <param name="recoveryCode">The new recovery code.</param>
public class MfaVerifyResult(MfaVerifyStatus status, string recoveryCode = null)
{
    /// <summary>Gets the status.</summary>
    public MfaVerifyStatus Status { get; } = status;

    /// <summary>Gets the recovery code to show once to the user, if the code completed the setup.</summary>
    public string RecoveryCode { get; } = recoveryCode;
}
