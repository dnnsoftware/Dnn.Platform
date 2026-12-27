// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Core.Security.Mfa;

using System;
using System.Text;

using DotNetNuke.Security.Mfa;

using NUnit.Framework;

[TestFixture]
public class TotpTests
{
    private static readonly byte[] Secret = Encoding.ASCII.GetBytes("12345678901234567890");

    // The SHA1 test vectors of RFC 6238 appendix B, cut to 6 digits
    [TestCase(59, "287082")]
    [TestCase(1111111109, "081804")]
    [TestCase(1111111111, "050471")]
    [TestCase(1234567890, "005924")]
    [TestCase(2000000000, "279037")]
    [TestCase(20000000000, "353130")]
    public void FindStep_WithRfc6238Code_ReturnsStep(long seconds, string code)
    {
        Assert.That(Totp.FindStep(Secret, code, DateTimeOffset.FromUnixTimeSeconds(seconds)), Is.EqualTo(seconds / 30));
    }

    [TestCase(-30, true)]
    [TestCase(30, true)]
    [TestCase(-60, false)]
    [TestCase(60, false)]
    public void FindStep_WithClockDrift_AcceptsOneStep(int drift, bool accepted)
    {
        var step = Totp.FindStep(Secret, "005924", DateTimeOffset.FromUnixTimeSeconds(1234567890 + drift));
        Assert.That(step.HasValue, Is.EqualTo(accepted));
    }

    [TestCase("")]
    [TestCase("5924")]
    public void FindStep_WithIncompleteCode_ReturnsNull(string code)
    {
        Assert.That(Totp.FindStep(Secret, code, DateTimeOffset.FromUnixTimeSeconds(1234567890)), Is.Null);
    }

    [TestCase("f", "MY")]
    [TestCase("foobar", "MZXW6YTBOI")]
    [TestCase("12345678901234567890", "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ")]
    public void ToBase32_ReturnsRfc4648Encoding(string value, string expected)
    {
        Assert.That(Totp.ToBase32(Encoding.ASCII.GetBytes(value)), Is.EqualTo(expected));
    }
}
