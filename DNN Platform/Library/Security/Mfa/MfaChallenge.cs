// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

/// <summary>A request to a user to enter a code.</summary>
public class MfaChallenge
{
    /// <summary>Gets or sets the setup, or <see langword="null"/> if the user already completed it.</summary>
    public MfaSetup Setup { get; set; }

    /// <summary>Gets or sets the encrypted token to pass on to <see cref="IMfaController.Verify"/>, or <see langword="null"/>.</summary>
    public string Token { get; set; }

    /// <summary>Gets or sets a value indicating whether the code could not be sent.</summary>
    public bool SendFailed { get; set; }
}
