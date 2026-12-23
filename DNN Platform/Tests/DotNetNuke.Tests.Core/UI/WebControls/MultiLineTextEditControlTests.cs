// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Core.UI.WebControls
{
    using System.Globalization;
    using System.IO;
    using System.Web.UI;

    using DotNetNuke.UI.WebControls;

    using NUnit.Framework;

    [TestFixture]
    public class MultiLineTextEditControlTests
    {
        [TestCase("", "")]
        [TestCase("Plain text", "Plain text")]
        [TestCase("<p>test</p>", "&lt;p&gt;test&lt;/p&gt;")]
        [TestCase("A & B", "A &amp; B")]
        [TestCase("<script>alert(document.domain)</script>", "&lt;script&gt;alert(document.domain)&lt;/script&gt;")]
        [TestCase("</textarea><script>alert(document.domain)</script>", "&lt;/textarea&gt;&lt;script&gt;alert(document.domain)&lt;/script&gt;")]
        [TestCase("<img src=x onError=alert(document.domain)>", "&lt;img src=x onError=alert(document.domain)&gt;")]
        [TestCase("<details/open/ontoggle=alert?.(document.domain)>", "&lt;details/open/ontoggle=alert?.(document.domain)&gt;")]
        [TestCase("</textarea><details/open/ontoggle=alert?.(document.domain)>", "&lt;/textarea&gt;&lt;details/open/ontoggle=alert?.(document.domain)&gt;")]
        public void Render_EncodesValueInTextarea(string value, string expected)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            using var htmlWriter = new HtmlTextWriter(writer);
            var control = new MultiLineTextEditControl
            {
                EditMode = PropertyEditorMode.Edit,
                Value = value,
            };

            control.RenderControl(htmlWriter);
            var html = writer.ToString();

            Assert.That(html, Does.Contain(">" + expected + "</textarea>"));
        }
    }
}
