// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Core.Services.GeneratedImage
{
    using System.IO;

    using DotNetNuke.Services.GeneratedImage;

    using NUnit.Framework;

    [TestFixture]
    public class ImageFilePathValidatorTests
    {
        private static readonly string[] AllowedFolders = { "/DesktopModules/", "/Images/", "/Portals/" };

        private static readonly string WebRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "DnnImageHandlerTests"));

        [TestCase("Portals/0/favicon.ico", "Portals/0/favicon.ico")]
        [TestCase("/Portals/0/favicon.ico", "Portals/0/favicon.ico")]
        [TestCase("  Portals/0/favicon.ico  ", "Portals/0/favicon.ico")]
        [TestCase("Images/spacer.gif", "Images/spacer.gif")]
        [TestCase("DesktopModules/MyModule/logo.png", "DesktopModules/MyModule/logo.png")]
        [TestCase("Portals/0/../0/favicon.ico", "Portals/0/favicon.ico")]
        [TestCase("Portals/0/Images/../favicon.ico", "Portals/0/favicon.ico")]
        public void TryResolvePath_ResolvesAFileInsideAnAllowedFolder(string requestedPath, string expectedRelativePath)
        {
            var validator = new ImageFilePathValidator(MapPath, AllowedFolders);

            var resolved = validator.TryResolvePath(requestedPath, out var physicalPath);

            Assert.That(resolved, Is.True);
            Assert.That(physicalPath, Is.EqualTo(PhysicalPath(expectedRelativePath)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("Icons/Sigma/Users_16X16_Standard.png")]
        [TestCase("bin/DotNetNuke.dll")]
        [TestCase("Portals/0/../../Icons/Sigma/Users_16X16_Standard.png")]
        [TestCase("/Portals/0/../../Icons/Sigma/Users_16X16_Standard.png")]
        [TestCase("Portals/0/../../bin/DotNetNuke.dll")]
        [TestCase("Portals/0/../../App_Data/Search/segments.gen")]
        [TestCase(@"Portals\0\..\..\Icons\Sigma\Users_16X16_Standard.png")]
        [TestCase("PortalsBackup/0/favicon.ico")]
        [TestCase("ImagesBackup/spacer.gif")]
        [TestCase("Portals/0/upload.jpg.resources")]
        [TestCase("Portals/0/upload.jpg.resources ")]
        [TestCase("Portals/0/upload.jpg.resources.")]
        [TestCase("Portals/0/upload.jpg.RESOURCES")]
        [TestCase("Portals/0/favicon.ico:hidden")]
        public void TryResolvePath_RefusesAnythingElse(string requestedPath)
        {
            var validator = new ImageFilePathValidator(MapPath, AllowedFolders);

            var resolved = validator.TryResolvePath(requestedPath, out var physicalPath);

            Assert.That(resolved, Is.False);
            Assert.That(physicalPath, Is.Null);
        }

        /// <summary>Stands in for <c>HttpServerUtility.MapPath</c>, which maps a virtual path onto the file system without resolving the relative segments in it.</summary>
        /// <param name="virtualPath">The virtual path to map.</param>
        /// <returns>The physical path <paramref name="virtualPath"/> refers to.</returns>
        private static string MapPath(string virtualPath)
        {
            var relativePath = virtualPath.Replace('\\', '/').TrimStart('/');
            return Path.Combine(WebRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string PhysicalPath(string relativePath)
        {
            return Path.Combine(WebRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
