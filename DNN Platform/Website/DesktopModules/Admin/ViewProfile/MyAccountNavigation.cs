// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.Admin.ViewProfile
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Web;

    using DotNetNuke.Abstractions;
    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Entities.Modules;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Tabs;
    using DotNetNuke.Modules.MyAccount;
    using DotNetNuke.Security.Permissions;

    /// <summary>Resolves member edit links to an accessible editor or the classic profile page.</summary>
    internal static class MyAccountNavigation
    {
        /// <summary>Resolves a member edit link, including the target section when a placement is available.</summary>
        /// <param name="navigation">DNN URL builder.</param>
        /// <param name="portal">Site and user context of the link.</param>
        /// <param name="legacyTab">Page that hosts the classic editor.</param>
        /// <param name="userId">ID of the member whose edit link is being rendered.</param>
        /// <param name="pageNumber">Classic editor page number; 2 selects the profile.</param>
        /// <returns>The configured editor URL or its classic fallback.</returns>
        internal static string EditUrl(INavigationManager navigation, PortalSettings portal, int legacyTab, int userId, int pageNumber)
        {
            if (userId >= 0 && userId == portal.UserId)
            {
                var settings = PortalController.Instance.GetPortalSettings(portal.PortalId, CultureInfo.CurrentUICulture.Name);
                var section = pageNumber == 2 ? "profile" : "account";
                if (settings.TryGetValue("MyAccountTabId", out var value) && int.TryParse(value, out var accountPage)
                    && GetModuleUrl(navigation, portal, accountPage, section) is string accountUrl)
                {
                    return accountUrl;
                }
            }

            return navigation.NavigateURL(legacyTab, "Profile", "userId=" + userId, "pageno=" + pageNumber);
        }

        private static string GetModuleUrl(INavigationManager navigation, PortalSettings portal, int pageId, string section)
        {
            if (pageId <= 0)
            {
                return null;
            }

            var tab = TabController.Instance.GetTab(pageId, portal.PortalId, false);
            if (tab == null || tab.PortalID != portal.PortalId || tab.IsDeleted || tab.DisableLink || !tab.HasBeenPublished
                || !string.IsNullOrEmpty(tab.Url) || !IsActive(tab.StartDate, tab.EndDate) || !TabPermissionController.CanViewPage(tab))
            {
                return null;
            }

            var primary = TabController.Instance.GetTabSettings(pageId)[AccountPlacements.PrimarySetting] as string;
            var placements = AccountPlacements.InPreferenceOrder(ModuleController.Instance.GetTabModules(pageId).Values, primary);
            var module = placements.FirstOrDefault(m =>
                IsActive(m.StartDate, m.EndDate) && ModulePermissionController.CanViewModule(m)
                && (m.TabModuleSettings["AccountSections"] is not string enabled || enabled.Split(',').Contains(section))
                && GetLayoutSections(m, portal).Contains(section));
            return module == null ? null : navigation.NavigateURL(pageId) + "#my-account-" + module.TabModuleID + "-" + section;
        }

        private static string[] GetLayoutSections(ModuleInfo module, PortalSettings portal)
        {
            var context = HttpContext.Current;
            var key = "MyAccountNavigation.LayoutSections." + module.TabModuleID;
            if (context.Items[key] is string[] cached)
            {
                return cached;
            }

            string[] sections;
            try
            {
                sections = AccountLayout.NavigationSections(
                    (string)module.TabModuleSettings["AccountLayout"],
                    context.Server.MapPath("~/DesktopModules/MyAccount"),
                    portal.HomeDirectoryMapPath,
                    portal.PortalId);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                sections = Array.Empty<string>();
            }

            context.Items[key] = sections;
            return sections;
        }

        private static bool IsActive(DateTime start, DateTime end)
        {
            var now = DateTime.Now;
            return (start == Null.NullDate || start < now) && (end == Null.NullDate || end > now);
        }
    }
}
