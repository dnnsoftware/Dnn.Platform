// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System;
    using System.Collections.Generic;
    using System.Dynamic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Web;
    using System.Web.WebPages;

    using DotNetNuke.Services.Localization;

    /// <summary>Renders deployed Razor layouts with placement-specific section helpers.</summary>
    internal static class AccountRazor
    {
        /// <summary>Builds a section anchor unique to its module placement.</summary>
        /// <param name="placementId">Tab module ID used to distinguish placements of the same module.</param>
        /// <param name="name">Section name used by the layout.</param>
        /// <returns>The HTML ID used by both navigation and the panel.</returns>
        internal static string SectionId(int placementId, string name) => "my-account-" + placementId.ToString(CultureInfo.InvariantCulture) + "-" + name;

        /// <summary>Executes the Razor view with the enabled sections for this placement.</summary>
        /// <param name="virtualPath">Application-relative path to the Razor view.</param>
        /// <param name="portalId">ID of the site that owns the template.</param>
        /// <param name="placementId">Tab module ID used to distinguish placements of the same module.</param>
        /// <param name="enabled">Section names enabled in the placement settings.</param>
        /// <param name="presentation">Configured section display mode.</param>
        /// <returns>The rendered layout with its control markers preserved.</returns>
        internal static AccountLayout Render(string virtualPath, int portalId, int placementId, string[] enabled, string presentation)
        {
            var context = HttpContext.Current;
            IDictionary<string, object> model = new ExpandoObject();
            model["Sections"] = Array.AsReadOnly(enabled);
            model["ShowNavigation"] = enabled.Length > 1 && presentation != "accordion";
            model["Presentation"] = enabled.Length == 1 ? "single" : presentation == "accordion" ? "accordion" : "tabs";
            model["PortalId"] = portalId;
            model["TabModuleId"] = placementId;
            model["SectionId"] = new Func<string, string>(name => SectionId(placementId, name));
            model["Label"] = new Func<string, string>(name => Localization.GetString(name, AccountLayout.Resources));
            model["Section"] = new Func<string, IHtmlString>(name => SectionMarker(enabled, name, string.Empty));
            model["SectionBody"] = new Func<string, IHtmlString>(name => SectionMarker(enabled, name, AccountLayout.BodyPrefix));
            foreach (var name in new[] { "Navigation", "Title", "Summary", "Photo" })
            {
                model[name] = new Func<IHtmlString>(() => Marker(name.ToLowerInvariant()));
            }

            var page = WebPageBase.CreateInstanceFromVirtualPath(virtualPath);
            page.Context = new HttpContextWrapper(context);
            page.VirtualPath = virtualPath;
            var viewContext = new WebPageContext(page.Context, page, model);
            using (var output = new StringWriter(CultureInfo.CurrentCulture))
            {
                page.ExecutePageHierarchy(viewContext, output);
                return new AccountLayout(output.ToString(), enabled);
            }
        }

        private static IHtmlString SectionMarker(string[] enabled, string name, string prefix)
        {
            if (!AccountLayout.Sections.Contains(name))
            {
                throw new FormatException("Unknown account section.");
            }

            return enabled.Contains(name) ? Marker(prefix + name) : new HtmlString(string.Empty);
        }

        private static IHtmlString Marker(string name) => new HtmlString("<!--dnn-account:" + name + "-->");
    }
}
