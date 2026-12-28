// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Security.Mfa;

/// <summary>What a user needs to set up a method of multi-factor authentication.</summary>
/// <param name="secret">The secret to store for the user.</param>
/// <param name="uri">The URI to show as a QR code.</param>
/// <param name="key">The key to type if the QR code can't be scanned.</param>
public class MfaSetup(string secret = "", string uri = null, string key = null)
{
    /// <summary>Gets the secret to store for the user. It is encrypted before it is stored.</summary>
    public string Secret { get; } = secret;

    /// <summary>Gets the URI to show as a QR code, or <see langword="null"/>.</summary>
    public string Uri { get; } = uri;

    /// <summary>Gets the key to type if the QR code can't be scanned, or <see langword="null"/>.</summary>
    public string Key { get; } = key;
}
