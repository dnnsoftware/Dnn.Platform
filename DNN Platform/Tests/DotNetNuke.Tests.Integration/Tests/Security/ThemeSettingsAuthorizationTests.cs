// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Integration.Tests.Security
{
    using System.Net;

    using DNN.Integration.Test.Framework;
    using DNN.Integration.Test.Framework.Helpers;
    using NUnit.Framework;

    [TestFixture]
    public class ThemeSettingsAuthorizationTests : IntegrationTestBase
    {
        private const string ThemesApi = "/API/PersonaBar/Themes/";

        [TestCase("GetEditableTokens", HttpStatusCode.OK)]
        [TestCase("GetEditableSettings?token=unknown-token", HttpStatusCode.BadRequest)]
        [TestCase("GetEditableValues?token=unknown-token&setting=Title", HttpStatusCode.BadRequest)]
        public void Editor_Read_Requires_Host(string action, HttpStatusCode hostStatus)
        {
            var admin = WebApiTestHelper.LoginAdministrator();
            var host = WebApiTestHelper.LoginHost();
            using var adminResponse = admin.GetContent(ThemesApi + action, waitHttpResponse: false, autoRedirect: false);
            using var hostResponse = host.GetContent(ThemesApi + action, waitHttpResponse: false, autoRedirect: false);

            Assert.That(adminResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(hostResponse.StatusCode, Is.EqualTo(hostStatus));
        }

        [Test]
        public void Editor_Save_Requires_Host()
        {
            var admin = WebApiTestHelper.LoginAdministrator();
            var host = WebApiTestHelper.LoginHost();
            var settings = new { token = "unknown-token" };
            using var adminResponse = admin.PostJson(ThemesApi + "UpdateTheme", settings, waitHttpResponse: false);
            using var hostResponse = host.PostJson(ThemesApi + "UpdateTheme", settings, waitHttpResponse: false);

            Assert.That(adminResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(hostResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(hostResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult(), Does.Contain("InvalidParameter"));
        }
    }
}
