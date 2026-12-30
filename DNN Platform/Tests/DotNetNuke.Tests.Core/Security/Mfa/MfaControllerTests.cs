// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Core.Security.Mfa;

using System;
using System.Collections.Generic;
using System.Data;

using DotNetNuke.Abstractions.Application;
using DotNetNuke.Abstractions.Portals;
using DotNetNuke.Data;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Security.Mfa;

using Moq;
using NUnit.Framework;

using OtpNet;

[TestFixture]
public class MfaControllerTests
{
    private const int PortalId = 3;

    private readonly UserInfo user = new UserInfo { UserID = 7, Username = "user name", };
    private readonly IPortalSettings portalSettings = Mock.Of<IPortalSettings>(p => p.PortalId == PortalId && p.PortalName == "Site: A & B");

    private Dictionary<string, string> settings;
    private Mock<DataProvider> dataProvider;
    private DataTable table;
    private TestEmailMfaProvider emailProvider;
    private MfaController controller;

    [SetUp]
    public void SetUp()
    {
        this.table = new DataTable();
        this.table.Columns.Add("Secret", typeof(string));
        this.table.Columns.Add("IsConfirmed", typeof(bool));
        this.table.Columns.Add("LockedUntil", typeof(DateTime));

        this.dataProvider = new Mock<DataProvider>(Mock.Of<IApplicationStatusInfo>());
        this.dataProvider.Setup(d => d.GetUserMfa(this.user.UserID, It.IsAny<string>())).Returns(() => this.table.CreateDataReader());
        this.dataProvider
            .Setup(d => d.SaveUserMfaSetup(this.user.UserID, It.IsAny<string>(), It.IsAny<string>()))
            .Callback((int _, string _, string secret) =>
            {
                this.table.Clear();
                this.table.Rows.Add(secret, false, DBNull.Value);
            });
        this.dataProvider.Setup(d => d.AddUserMfaAttempt(this.user.UserID, It.IsAny<string>(), 5, 15)).Returns(true);
        this.dataProvider
            .Setup(d => d.UseUserMfaCode(this.user.UserID, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(), It.IsAny<string>()))
            .Returns(true)
            .Callback(() => this.table.Rows[0]["IsConfirmed"] = true);

        this.settings = new Dictionary<string, string> { [MfaController.ProviderSetting] = TotpMfaProvider.ProviderName, };
        var portalController = new Mock<IPortalController>();
        portalController.Setup(p => p.GetPortalSettings(PortalId)).Returns(this.settings);
        this.emailProvider = new TestEmailMfaProvider();
        this.controller = new MfaController([new TotpMfaProvider(), this.emailProvider,], portalController.Object, this.dataProvider.Object);
    }

    [TearDown]
    public void TearDown() => this.table.Dispose();

    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("Totp", "Totp")]
    [TestCase("Email", "Email")]
    [TestCase("Uninstalled", "Totp")]
    public void GetProvider_ReturnsSelectedProvider(string setting, string expected)
    {
        this.settings[MfaController.ProviderSetting] = setting;
        Assert.That(this.controller.GetProvider(PortalId)?.Name, Is.EqualTo(expected));
    }

    [TestCase(null, 5)]
    [TestCase("0", 5)]
    [TestCase("-1", 5)]
    [TestCase("8", 8)]
    public void GetMaxFailures_ReturnsSettingOrDefault(string setting, int expected)
    {
        this.settings[MfaController.MaxFailuresSetting] = setting;
        Assert.That(this.controller.GetMaxFailures(PortalId), Is.EqualTo(expected));
    }

    [Test]
    public void Totp_SetupThenLogin_ReturnsRecoveryCodeOnlyOnce()
    {
        var challenge = this.controller.Start(this.user, this.portalSettings);
        Assert.That(challenge.Setup.Uri, Does.StartWith("otpauth://totp/").And.Contain(challenge.Setup.Key).And.Contain("issuer=Site%3A%20A%20%26%20B"));
        Assert.That(this.table.Rows[0]["Secret"], Does.Not.Contain(challenge.Setup.Key));

        var totp = new Totp(Base32Encoding.ToBytes(challenge.Setup.Key));
        var result = this.controller.Verify(this.user, PortalId, challenge.Token, totp.ComputeTotp().Insert(3, " "));
        Assert.That(result.Status, Is.EqualTo(MfaVerifyStatus.Verified));
        Assert.That(result.RecoveryCode, Does.Match("^([A-Z2-7]{4}-){3}[A-Z2-7]{4}$"));

        challenge = this.controller.Start(this.user, this.portalSettings);
        Assert.That(challenge.Setup, Is.Null);
        result = this.controller.Verify(this.user, PortalId, challenge.Token, totp.ComputeTotp());
        Assert.That(result.Status, Is.EqualTo(MfaVerifyStatus.Verified));
        Assert.That(result.RecoveryCode, Is.Null);
    }

    [TestCase(-120, false)]
    [TestCase(120, false)]
    [TestCase(-30, true)]
    [TestCase(0, true)]
    public void Totp_CodeOfOtherTime_IsAcceptedOnlyIfClose(int seconds, bool valid)
    {
        var setup = this.controller.Start(this.user, this.portalSettings).Setup;
        var code = new Totp(Base32Encoding.ToBytes(setup.Key)).ComputeTotp(DateTime.UtcNow.AddSeconds(seconds));
        Assert.That(this.controller.Verify(this.user, PortalId, null, code).Status, Is.EqualTo(valid ? MfaVerifyStatus.Verified : MfaVerifyStatus.Invalid));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("12345")]
    [TestCase("abcdef")]
    [TestCase("AAAA-AAAA-AAAA-AAAA")]
    public void Verify_WithMalformedCode_IsInvalid(string code)
    {
        this.controller.Start(this.user, this.portalSettings);
        Assert.That(this.controller.Verify(this.user, PortalId, null, code).Status, Is.EqualTo(MfaVerifyStatus.Invalid));
    }

    [Test]
    public void Verify_WhenLockedOut_DoesNotCheckCode()
    {
        var setup = this.controller.Start(this.user, this.portalSettings).Setup;
        this.dataProvider.Setup(d => d.AddUserMfaAttempt(this.user.UserID, It.IsAny<string>(), 5, 15)).Returns(false);
        var code = new Totp(Base32Encoding.ToBytes(setup.Key)).ComputeTotp();
        Assert.That(this.controller.Verify(this.user, PortalId, null, code).Status, Is.EqualTo(MfaVerifyStatus.LockedOut));
    }

    [Test]
    public void Verify_WhenCodeWasUsed_IsInvalid()
    {
        var setup = this.controller.Start(this.user, this.portalSettings).Setup;
        this.dataProvider
            .Setup(d => d.UseUserMfaCode(this.user.UserID, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(), It.IsAny<string>()))
            .Returns(false);
        var code = new Totp(Base32Encoding.ToBytes(setup.Key)).ComputeTotp();
        Assert.That(this.controller.Verify(this.user, PortalId, null, code).Status, Is.EqualTo(MfaVerifyStatus.Invalid));
    }

    [Test]
    public void Verify_WithRecoveryCode_IsRecoveredOnlyAfterSetup()
    {
        this.dataProvider.Setup(d => d.UseUserMfaRecoveryCode(this.user.UserID, "Totp", It.IsAny<string>())).Returns(true);
        this.controller.Start(this.user, this.portalSettings);
        Assert.That(this.controller.Verify(this.user, PortalId, null, "aaaa-bbbb-cccc-dddd").Status, Is.EqualTo(MfaVerifyStatus.Invalid));

        this.table.Rows[0]["IsConfirmed"] = true;
        Assert.That(this.controller.Verify(this.user, PortalId, null, "aaaa-bbbb-cccc-dddd").Status, Is.EqualTo(MfaVerifyStatus.Recovered));
    }

    [Test]
    public void Email_CodeNeedsItsToken()
    {
        this.settings[MfaController.ProviderSetting] = EmailMfaProvider.ProviderName;
        var challenge = this.controller.Start(this.user, this.portalSettings);
        Assert.That(this.emailProvider.Code, Does.Match("^[0-9]{6}$"));
        Assert.That(this.controller.Verify(this.user, PortalId, null, this.emailProvider.Code).Status, Is.EqualTo(MfaVerifyStatus.Invalid));
        Assert.That(this.controller.Verify(this.user, PortalId, challenge.Token, "x").Status, Is.EqualTo(MfaVerifyStatus.Invalid));
        Assert.That(this.controller.Verify(this.user, PortalId, challenge.Token, this.emailProvider.Code).Status, Is.EqualTo(MfaVerifyStatus.Verified));
    }

    [TestCase(9, true)]
    [TestCase(11, false)]
    public void Email_CodeExpires(int minutes, bool valid)
    {
        var sent = DateTime.UtcNow.AddMinutes(-minutes).Ticks;
        Assert.That(this.emailProvider.VerifyCode(this.user, string.Empty, sent + ":123456", "123456"), Is.EqualTo(valid ? sent : null));
    }

    private sealed class TestEmailMfaProvider : EmailMfaProvider
    {
        public string Code { get; private set; }

        protected override void SendEmail(UserInfo user, IPortalSettings portalSettings, string code) => this.Code = code;
    }
}
