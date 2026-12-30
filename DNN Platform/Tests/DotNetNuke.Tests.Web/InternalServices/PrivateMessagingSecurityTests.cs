// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information
namespace DotNetNuke.Tests.Web.InternalServices
{
    using System;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Web;
    using System.Web.Http;

    using DotNetNuke.Abstractions.Application;
    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Services.Social.Messaging;
    using DotNetNuke.Services.Social.Messaging.Internal;
    using DotNetNuke.Services.Social.Messaging.Internal.Views;
    using DotNetNuke.Tests.Utilities.Mocks;

    using Moq;

    using Newtonsoft.Json.Linq;

    using NUnit.Framework;

    using ComposeController = DotNetNuke.Web.InternalServices.MessagingServiceController;
    using CoreMessagingController = DotNetNuke.Modules.CoreMessaging.Services.MessagingServiceController;

    [TestFixture]
    [NonParallelizable]
    public class PrivateMessagingSecurityTests
    {
        private const int UserId = 3;
        private const int ConversationId = 17;
        private const int PageSize = 10;
        private const string NewBody = "<note\r\nA & B &lt; & <br /> 東京\nthird\rfourth";
        private const string EncodedNewBody = "&lt;note\r\nA &amp; B &amp;lt; &amp; &lt;br /&gt; 東京\nthird\rfourth";
        private const string FormattedNewBody = "&lt;note<br />A &amp; B &amp;lt; &amp; &lt;br /&gt; 東京<br />third<br />fourth";

        private Mock<IPortalController> portalController;
        private Mock<IInternalMessagingController> internalMessaging;
        private IApplicationStatusInfo appStatus;

        [SetUp]
        public void SetUp()
        {
            this.appStatus = Mock.Of<IApplicationStatusInfo>(status => status.Status == UpgradeStatus.Upgrade);
            this.portalController = new Mock<IPortalController>();
            this.portalController.Setup(controller => controller.GetCurrentPortalSettings()).Returns(new PortalSettings());
            PortalController.SetTestableInstance(this.portalController.Object);
            var users = new Mock<IUserController>();
            users.Setup(controller => controller.GetCurrentUserInfo()).Returns(new UserInfo { UserID = UserId, PortalID = 0 });
            UserController.SetTestableInstance(users.Object);
            this.internalMessaging = new Mock<IInternalMessagingController>();
            InternalMessagingController.SetTestableInstance(this.internalMessaging.Object);
        }

        [TearDown]
        public void TearDown()
        {
            InternalMessagingController.ClearInstance();
            MessagingController.ClearInstance();
            PortalController.ClearInstance();
            UserController.ClearInstance();
        }

        [TestCase("<note\nA & B", "&lt;note\nA &amp; B")]
        [TestCase(NewBody, EncodedNewBody)]
        public void Create_EncodesTheUrlDecodedBodyBeforeSending(string body, string expected)
        {
            var messaging = new Mock<IMessagingController>();
            MessagingController.SetTestableInstance(messaging.Object);
            using var configuration = new HttpConfiguration();
            using var request = CreateRequest(configuration);
            using var controller = new ComposeController(this.portalController.Object, this.appStatus, Mock.Of<IPortalGroupController>()) { Request = request };

            using var response = controller.Create(new ComposeController.CreateDTO { Body = HttpUtility.UrlEncode(body), Subject = "Notes" });

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            messaging.Verify(service => service.SendMessage(It.Is<Message>(message => message.Body == expected), null, null, null), Times.Once);
        }

        [TestCase("Inbox")]
        [TestCase("Sentbox")]
        [TestCase("Archived")]
        [TestCase("Thread")]
        public void ReadActions_ReturnOnlyEncodedTextAndControlledLineBreaks(string action)
        {
            var storedBodies = new[] { "<note\r\nhello\n<strong>text</strong>", EncodedNewBody, string.Empty, null };
            var conversations = storedBodies.Select(body => new MessageConversationView { Body = HtmlUtils.ConvertToHtml(body) }).ToList();
            var box = new MessageBoxView { Conversations = conversations };
            var threads = new MessageThreadsView { Conversations = conversations.Select(conversation => new MessageThreadView { Conversation = conversation }).ToList() };
            this.internalMessaging.Setup(service => service.GetRecentInbox(UserId, -1, PageSize)).Returns(box);
            this.internalMessaging.Setup(service => service.GetRecentSentbox(UserId, -1, PageSize)).Returns(box);
            this.internalMessaging.Setup(service => service.GetArchivedMessages(UserId, -1, PageSize)).Returns(box);
            this.internalMessaging.Setup(service => service.GetMessageThread(ConversationId, UserId, -1, PageSize, ref It.Ref<int>.IsAny)).Returns(threads);
            using var configuration = new HttpConfiguration();
            using var request = CreateRequest(configuration);
            using var controller = this.CreateCoreMessagingController(request);

            using var response = action switch
            {
                "Inbox" => controller.Inbox(-1, PageSize),
                "Sentbox" => controller.Sentbox(-1, PageSize),
                "Archived" => controller.Archived(-1, PageSize),
                _ => controller.Thread(ConversationId, -1, PageSize),
            };

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var returned = ((ObjectContent)response.Content).Value;
            var returnedBodies = returned is MessageThreadsView threadView
                ? threadView.Conversations.Select(thread => thread.Conversation.Body)
                : ((MessageBoxView)returned).Conversations.Select(conversation => conversation.Body);
            Assert.That(returnedBodies, Is.EqualTo(new[] { "&lt;note<br />hello<br />&lt;strong&gt;text&lt;/strong&gt;", FormattedNewBody, string.Empty, null }));
        }

        [Test]
        public void Reply_EncodesTheStoredBodyAndFormatsTheImmediateResponse()
        {
            MockComponentProvider.ResetContainer();
            try
            {
                MockComponentProvider.CreateDataProvider().Setup(provider => provider.GetDatabaseTimeUtc()).Returns(DateTime.UtcNow);
                this.internalMessaging.Setup(service => service.ReplyMessage(ConversationId, EncodedNewBody, null)).Returns(42);
                this.internalMessaging.Setup(service => service.GetMessage(42)).Returns(new Message { MessageID = 42, Body = EncodedNewBody });
                using var configuration = new HttpConfiguration();
                using var request = CreateRequest(configuration);
                using var controller = this.CreateCoreMessagingController(request);

                using var response = controller.Reply(new CoreMessagingController.ReplyDTO { ConversationId = ConversationId, Body = HttpUtility.UrlEncode(NewBody) });

                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                this.internalMessaging.Verify(service => service.ReplyMessage(ConversationId, EncodedNewBody, null), Times.Once);
                var result = JObject.FromObject(((ObjectContent)response.Content).Value);
                Assert.That((string)result["Conversation"]["Body"], Is.EqualTo(FormattedNewBody));
            }
            finally
            {
                MockComponentProvider.ResetContainer();
            }
        }

        private static HttpRequestMessage CreateRequest(HttpConfiguration configuration)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "http://localhost/");
            request.SetConfiguration(configuration);
            return request;
        }

        private CoreMessagingController CreateCoreMessagingController(HttpRequestMessage request)
        {
            return new CoreMessagingController(this.portalController.Object, this.appStatus, Mock.Of<IPortalGroupController>(), Mock.Of<IHostSettings>()) { Request = request };
        }
    }
}
