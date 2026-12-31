// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information
namespace DotNetNuke.Tests.Core.Services.Mail;

using System;
using System.Text;

using DotNetNuke.Abstractions.Application;
using DotNetNuke.Entities.Controllers;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Security.Membership;
using DotNetNuke.Services.Mail;
using DotNetNuke.Tests.Utilities.Fakes;
using DotNetNuke.Tests.Utilities.Mocks;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

/// <summary>Several users can have the email address of the site, which is the address of its administrator.</summary>
[TestFixture]
public class MailFromNameTests
{
    private const int PortalId = 0;
    private const int AdministratorId = 1;
    private const int SameEmailUserId = 2;
    private const int EditorId = 3;
    private const string SiteEmail = "info@example.com";
    private const string EditorEmail = "editor@example.com";

    private MailInfo sentMail;
    private PortalSettings portalSettings;
    private FakeServiceProvider serviceProvider;

    [SetUp]
    public void SetUp()
    {
        MockComponentProvider.ResetContainer();
        MockComponentProvider.CreateDataCacheProvider();
        MockComponentProvider.CreateLocalizationProvider();

        var dataProvider = MockComponentProvider.CreateDataProvider();
        dataProvider.Setup(p => p.GetSingleUserByEmail(PortalId, It.Is<string>(email => SiteEmail.Equals(email, StringComparison.OrdinalIgnoreCase)))).Returns(SameEmailUserId);
        dataProvider.Setup(p => p.GetSingleUserByEmail(PortalId, EditorEmail)).Returns(EditorId);

        var membershipProvider = MockComponentProvider.CreateNew<MembershipProvider>();
        foreach (var user in new[]
                 {
                     CreateUser(AdministratorId, "Site Administrator", SiteEmail),
                     CreateUser(SameEmailUserId, "Somebody Else", SiteEmail),
                     CreateUser(EditorId, "An Editor", EditorEmail),
                 })
        {
            membershipProvider.Setup(p => p.GetUser(PortalId, user.UserID)).Returns(user);
            membershipProvider.Setup(p => p.GetUserByUserName(PortalId, user.Username)).Returns(user);
        }

        this.sentMail = null;
        var mailProvider = MockComponentProvider.CreateNew<MailProvider>();
        mailProvider
            .Setup(p => p.SendMail(It.IsAny<MailInfo>(), It.IsAny<SmtpInfo>()))
            .Callback((MailInfo mail, SmtpInfo _) => this.sentMail = mail)
            .Returns(string.Empty);

        this.portalSettings = new PortalSettings { PortalId = PortalId, AdministratorId = AdministratorId, Email = SiteEmail, };

        var portalController = new Mock<IPortalController>();
        portalController.Setup(c => c.GetPortal(PortalId)).Returns(new PortalInfo { PortalID = PortalId, });
        portalController.Setup(c => c.GetCurrentPortalSettings()).Returns(this.portalSettings);
        PortalController.SetTestableInstance(portalController.Object);

        var userController = new Mock<IUserController>();
        userController.Setup(c => c.GetUserById(PortalId, EditorId)).Returns(CreateUser(EditorId, "An Editor", EditorEmail));
        UserController.SetTestableInstance(userController.Object);

        var hostController = new Mock<IHostController>();
        hostController.Setup(c => c.GetString("SMTPServer")).Returns("mail.example.com");
        var hostSettingsService = hostController.As<IHostSettingsService>();

        this.serviceProvider = FakeServiceProvider.Setup(services =>
        {
            services.AddSingleton(hostSettingsService.Object);
            services.AddSingleton(portalController.Object);
            services.AddSingleton(userController.Object);
        });
    }

    [TearDown]
    public void TearDown()
    {
        this.serviceProvider.Dispose();
        FakeServiceProvider.Reset();
        PortalController.ClearInstance();
        UserController.ClearInstance();
        MockComponentProvider.ResetContainer();
    }

    [Test]
    public void SendMail_Notification_IsFromTheAdministrator()
    {
        Mail.SendMail(PortalId, EditorId, MessageType.PasswordUpdated, this.portalSettings);

        Assert.That(this.sentMail.From, Is.EqualTo("Site Administrator < info@example.com >"));
    }

    [TestCase(SiteEmail, "Site Administrator")]
    [TestCase("INFO@example.com", "Site Administrator")]
    [TestCase(EditorEmail, "An Editor")]
    [TestCase("nobody@example.com", null)]
    public void SendMail_FromNameBelongsToTheSender(string mailFrom, string expectedName)
    {
        Mail.SendMail(mailFrom, mailFrom, "to@example.com", string.Empty, string.Empty, string.Empty, MailPriority.Normal, "subject", MailFormat.Text, Encoding.UTF8, "body", new MailAttachment[0], string.Empty, string.Empty, string.Empty, string.Empty, false);

        Assert.That(this.sentMail.FromName, Is.EqualTo(expectedName));
    }

    private static UserInfo CreateUser(int userId, string displayName, string email)
    {
        var user = new UserInfo { UserID = userId, PortalID = PortalId, Username = $"user{userId}", DisplayName = displayName, Email = email, };
        user.Profile = new UserProfile(user);
        return user;
    }
}
