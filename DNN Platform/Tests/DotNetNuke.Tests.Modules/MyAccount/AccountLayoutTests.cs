// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Modules.MyAccount
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Web.UI;
    using System.Xml;

    using DotNetNuke.Modules.MyAccount;
    using DotNetNuke.Tests.Utilities.Fakes;
    using NUnit.Framework;

    [TestFixture]
    public class AccountLayoutTests
    {
        private const string ProfileSlot = "<slot name=\"profile\" />";

        [Test]
        public void DeployedViewsAreScopedToTheSharedDirectoryAndCurrentSite()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var shared = Path.Combine(root, "Razor");
            var site = Path.Combine(shared, "7");
            Directory.CreateDirectory(site);
            try
            {
                File.WriteAllText(Path.Combine(shared, "_Member.cshtml"), string.Empty);
                File.WriteAllText(Path.Combine(site, "_Member.cshtml"), string.Empty);
                foreach (var name in new[] { "Other.cshtml", "_Draft-old.cshtml", "_Layout-old.cshtml", "_PageStart.cshtml", "_ViewStart.cshtml", "_AppStart.cshtml", "_Layout.cshtml", "_Member.backup.cshtml", "_Member.html" })
                {
                    File.WriteAllText(Path.Combine(site, name), string.Empty);
                }

                var files = AccountLayout.RazorFiles(root, 7);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(files.Keys, Is.EquivalentTo(new[] { "razor:shared:Member", "razor:7:Member" }));
                    Assert.That(files["razor:shared:Member"], Is.EqualTo("~/DesktopModules/MyAccount/Razor/_Member.cshtml"));
                    Assert.That(files["razor:7:Member"], Is.EqualTo("~/DesktopModules/MyAccount/Razor/7/_Member.cshtml"));
                    Assert.That(AccountLayout.RazorFiles(root, 8).Keys, Is.EqualTo(new[] { "razor:shared:Member" }));
                    Assert.That(AccountLayout.NavigationSections("razor:7:Member", root, null, 8), Is.Empty);
                    Assert.That(AccountLayout.NavigationSections("razor:Member", root, null, 7), Is.Empty);
                    Assert.That(AccountLayout.NavigationSections("razor:shared:7/_Member", root, null, 7), Is.Empty);
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void RazorNavigationSurvivesReplacementWithoutOpeningTheView()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var directory = Directory.CreateDirectory(Path.Combine(root, "Razor", "7"));
            var path = Path.Combine(directory.FullName, "_Member.cshtml");
            try
            {
                File.WriteAllText(path, "First deployment");
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.That(AccountLayout.NavigationSections("razor:7:Member", root, null, 7), Is.EqualTo(AccountLayout.Sections));
                }

                File.WriteAllText(path, "Second deployment");
                File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(1));
                Assert.That(AccountLayout.NavigationSections("razor:7:Member", root, null, 7), Is.EqualTo(AccountLayout.Sections));

                File.Delete(path);
                Assert.That(AccountLayout.NavigationSections("razor:7:Member", root, null, 7), Is.Empty);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void RazorMayReorderTheEnabledSectionsAndProvideItsOwnPanels()
        {
            var layout = new AccountLayout("<!--dnn-account:body-profile--><!--dnn-account:account-->", new[] { "account", "profile" });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(layout.SectionOrder, Is.EqualTo(new[] { "profile", "account" }));
                Assert.That(layout.HasTemplatePanels, Is.True);
            }
        }

        [TestCase("<!--dnn-account:profile-->")]
        [TestCase("<!--dnn-account:profile--><!--dnn-account:account--><!--dnn-account:security-->")]
        [TestCase("<!--dnn-account:profile--><!--dnn-account:account--><!--dnn-account:body-account-->")]
        public void RazorMustRenderEveryEnabledSectionExactlyOnce(string rendered)
        {
            Assert.Throws<FormatException>(() => new AccountLayout(rendered, new[] { "account", "profile" }));
        }

        [Test]
        public void OnlyDeployedLayoutsAreAvailableAndRetiredChoicesUseTheDefault()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var portal = Path.Combine(root, "Portals", "7");
            var templates = Directory.CreateDirectory(Path.Combine(root, "Templates"));
            try
            {
                File.WriteAllText(Path.Combine(templates.FullName, AccountLayout.DefaultName), "<slot name=\"account\" />");
                var razor = Directory.CreateDirectory(Path.Combine(root, "Razor"));
                File.WriteAllText(Path.Combine(razor.FullName, "web.config"), string.Empty);
                Assert.That(AccountLayout.Files(root, portal).Keys, Is.EqualTo(new[] { AccountLayout.DefaultName }));
                Assert.That(AccountLayout.RazorFiles(root, 7), Is.Empty);
                Assert.That(AccountLayout.NavigationSections("(custom)", root, portal, 7), Is.EqualTo(new[] { "account" }));

                File.WriteAllText(Path.Combine(templates.FullName, "Profile.html"), ProfileSlot);
                Assert.That(AccountLayout.NavigationSections("Profile.html", root, portal, 7), Is.EqualTo(new[] { "profile" }));
                File.WriteAllText(Path.Combine(razor.FullName, "_Member.cshtml"), string.Empty);
                Assert.That(AccountLayout.RazorFiles(root, 7).Keys, Is.EqualTo(new[] { "razor:shared:Member" }));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void SlotLayoutPreservesSectionOrderAndEncodesClassNames()
        {
            var layout = new AccountLayout("<div class=\"team@work &amp; partners\">" + ProfileSlot + "<slot name=\"account\" /></div>");
            using (var output = new StringWriter())
            using (var writer = new HtmlTextWriter(output))
            {
                layout.Render(writer, name => writer.Write("[" + name + "]"));

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(layout.SectionOrder, Is.EqualTo(new[] { "profile", "account" }));
                    Assert.That(output.ToString(), Does.Contain("team@work &amp; partners"));
                    Assert.That(output.ToString(), Does.Contain("[profile][account]"));
                }
            }
        }

        [Test]
        public void DuplicateSectionIsRejected()
        {
            Assert.Throws<FormatException>(() => new AccountLayout("<section>" + ProfileSlot + ProfileSlot + "</section>"));
        }

        [TestCase("<main>" + ProfileSlot + "</main>")]
        [TestCase("<div id=\"custom\">" + ProfileSlot + "</div>")]
        [TestCase("<div>Text" + ProfileSlot + "</div>")]
        [TestCase("<div>" + ProfileSlot + "<slot name=\"other\" /></div>")]
        public void SlotLayoutsRejectUnsupportedMarkup(string markup)
        {
            Assert.Throws<FormatException>(() => new AccountLayout(markup));
        }

        [Test]
        public void SlotLayoutsRejectDocumentTypeDeclarations()
        {
            Assert.Throws<XmlException>(() => new AccountLayout("<!DOCTYPE slot>" + ProfileSlot));
        }

        [Test]
        public void InvalidPortalOverrideFallsBackToBundledSections()
        {
            using var services = FakeServiceProvider.Setup();
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var portal = Path.Combine(root, "Portals", "7");
            try
            {
                var bundled = Directory.CreateDirectory(Path.Combine(root, "Templates"));
                var custom = Directory.CreateDirectory(Path.Combine(portal, "MyAccount", "Templates"));
                File.WriteAllText(Path.Combine(bundled.FullName, AccountLayout.DefaultName), ProfileSlot);
                File.WriteAllText(Path.Combine(custom.FullName, AccountLayout.DefaultName), "<section />");

                var sections = AccountLayout.NavigationSections(AccountLayout.DefaultName, root, portal, 7);

                Assert.That(sections, Is.EqualTo(new[] { "profile" }));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestCase(32, true)]
        [TestCase(33, false)]
        public void NestedWrappersRespectDepthLimit(int depth, bool accepted)
        {
            var markup = string.Concat(Enumerable.Repeat("<div>", depth)) + ProfileSlot + string.Concat(Enumerable.Repeat("</div>", depth));
            if (accepted)
            {
                Assert.That(new AccountLayout(markup).SectionOrder, Is.EqualTo(new[] { "profile" }));
            }
            else
            {
                Assert.Throws<FormatException>(() => new AccountLayout(markup));
            }
        }

        [TestCase(16000, true)]
        [TestCase(16001, false)]
        public void FileLayoutsRespectCharacterLimit(int length, bool accepted)
        {
            var file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, ProfileSlot.PadRight(length));
                if (accepted)
                {
                    Assert.That(AccountLayout.FromFile(file).SectionOrder, Is.EqualTo(new[] { "profile" }));
                }
                else
                {
                    Assert.Throws<FormatException>(() => AccountLayout.FromFile(file));
                }
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
