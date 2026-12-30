// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Core.UI.WebControls
{
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Web;
    using System.Web.UI;

    using DotNetNuke.Common.Internal;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Services.Localization;
    using DotNetNuke.UI.WebControls;

    using Moq;

    using NUnit.Framework;

    [TestFixture]
    public class PagingControlTests
    {
        [SetUp]
        public void SetUp()
        {
            PortalController.SetTestableInstance(Mock.Of<IPortalController>());
            var globals = new Mock<IGlobals>();
            globals.Setup(g => g.NavigateURL(It.IsAny<int>(), string.Empty, It.IsAny<string[]>()))
                .Returns((int tabId, string controlKey, string[] parameters) => "https://example.test/Default.aspx?" + string.Join("&", parameters));
            TestableGlobals.SetTestableInstance(globals.Object);

            var localization = new Mock<ILocalizationProvider>();
            localization.Setup(l => l.GetString("Pages", null, null, It.IsAny<PortalSettings>(), false))
                .Returns("Page {0} of {1}");
            localization.Setup(l => l.GetString(It.IsAny<string>(), It.IsAny<string>()))
                .Returns((string key, string resourceFileRoot) => key);
            LocalizationProvider.SetTestableInstance(localization.Object);
        }

        [TearDown]
        public void TearDown()
        {
            TestableGlobals.ClearInstance();
            LocalizationProvider.ClearInstance();
            PortalController.ClearInstance();
        }

        [Test]
        public void Render_EncodesEveryLinkAttributeWithoutChangingUrl(
            [Values("", "active")] string cssClass,
            [Values(
                "filter=\"><svg onload=\"alert('XSS-'+document.domain)\">",
                "filter=%22%3E%3Csvg%20onload%3D%22alert('XSS-'%2Bdocument.domain)%22%3E",
                "filter=A+B%20C%26D%3DE%25&language=fr-FR",
                "filter=café &amp; &#34; < > ' \"")] string parameters)
        {
            using var pager = new PagingControl
            {
                CurrentPage = 2,
                PageSize = 10,
                TotalRecords = 100,
                TabID = 1,
                QuerystringParams = parameters,
                CSSClassLinkActive = cssClass,
            };

            var html = Render(pager);
            var links = GetAnchors(html);

            Assert.That(links.Select(link => link.Text), Is.EqualTo(new[] { "First", "Previous", "1", "3", "4", "5", "6", "7", "8", "9", "10", "Next", "Last" }));
            var pages = new[] { 1, 1, 1, 3, 4, 5, 6, 7, 8, 9, 10, 3, 10 };
            Assert.Multiple(() =>
            {
                Assert.That(html, Does.Not.Contain("<svg"));
                for (var i = 0; i < links.Length; i++)
                {
                    var link = links[i];
                    var expectedUrl = "https://example.test/Default.aspx?" + parameters + "&currentpage=" + pages[i].ToString(CultureInfo.InvariantCulture);
                    Assert.That(HttpUtility.HtmlDecode(link.Href), Is.EqualTo(expectedUrl), link.Text);
                    Assert.That(link.CssClass, Is.EqualTo(cssClass.Length == 0 ? null : cssClass));
                }
            });
        }

        [TestCase(1, 100, 11)]
        [TestCase(10, 100, 7)]
        [TestCase(1, 10, 0)]
        public void Render_PreservesInactiveLinks(int currentPage, int totalRecords, int expectedLinks)
        {
            using var pager = new PagingControl
            {
                CurrentPage = currentPage,
                PageSize = 10,
                TotalRecords = totalRecords,
                TabID = 1,
                QuerystringParams = "filter=%22%3E",
                CSSClassLinkInactive = "inactive",
            };

            var html = Render(pager);
            var links = GetAnchors(html);
            var spans = GetSpans(html);

            Assert.Multiple(() =>
            {
                Assert.That(links.Count, Is.EqualTo(expectedLinks));
                Assert.That(spans.Select(span => span.Text), Does.Contain("[" + currentPage.ToString(CultureInfo.InvariantCulture) + "]"));
                Assert.That(spans.All(span => span.CssClass == "inactive"), Is.True);
            });
        }

        private static string Render(PagingControl pager)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            using var htmlWriter = new HtmlTextWriter(writer);
            pager.RenderControl(htmlWriter);
            return writer.ToString();
        }

        private static AnchorInfo[] GetAnchors(string html)
        {
            var matches = Regex.Matches(html, "<a\\s+(?<attrs>(?:[^\"'>]|\"[^\"]*\")*)>(?<text>.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return matches.Cast<System.Text.RegularExpressions.Match>()
                .Select(match =>
                {
                    var attributes = match.Groups["attrs"].Value;
                    var text = HttpUtility.HtmlDecode(match.Groups["text"].Value).Trim();
                    var href = Regex.Match(attributes, "href=\"([^\"]*)\"", RegexOptions.IgnoreCase).Groups[1].Value;
                    var cssClassMatch = Regex.Match(attributes, "class=\"([^\"]*)\"", RegexOptions.IgnoreCase);
                    return new AnchorInfo(href, cssClassMatch.Success ? cssClassMatch.Groups[1].Value : null, text);
                })
                .ToArray();
        }

        private static SpanInfo[] GetSpans(string html)
        {
            var matches = Regex.Matches(html, "<span\\s+([^>]*?)>(.*?)</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return matches.Cast<System.Text.RegularExpressions.Match>()
                .Select(match =>
                {
                    var attributes = match.Groups[1].Value;
                    var text = HttpUtility.HtmlDecode(match.Groups[2].Value).Trim();
                    var cssClassMatch = Regex.Match(attributes, "class=\"([^\"]*)\"", RegexOptions.IgnoreCase);
                    return new SpanInfo(cssClassMatch.Success ? cssClassMatch.Groups[1].Value : null, text);
                })
                .ToArray();
        }

        private sealed class AnchorInfo
        {
            public AnchorInfo(string href, string cssClass, string text)
            {
                this.Href = href;
                this.CssClass = cssClass;
                this.Text = text;
            }

            public string Href { get; }

            public string CssClass { get; }

            public string Text { get; }
        }

        private sealed class SpanInfo
        {
            public SpanInfo(string cssClass, string text)
            {
                this.CssClass = cssClass;
                this.Text = text;
            }

            public string CssClass { get; }

            public string Text { get; }
        }
    }
}
