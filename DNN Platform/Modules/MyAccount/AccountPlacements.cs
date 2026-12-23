// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System.Collections.Generic;
    using System.Linq;

    using DotNetNuke.Entities.Modules;

    /// <summary>Identifies the placements that can handle member edit links on a page.</summary>
    internal static class AccountPlacements
    {
        /// <summary>Page setting containing the preferred tab module ID.</summary>
        internal const string PrimarySetting = "MyAccount.PrimaryTabModuleId";

        /// <summary>Orders My Account placements by preference, then by module order.</summary>
        /// <param name="pageModules">The modules placed on the destination page.</param>
        /// <param name="primary">The tab module ID saved for this page, if any.</param>
        /// <returns>Active placements to check for access and section availability.</returns>
        internal static IEnumerable<ModuleInfo> InPreferenceOrder(IEnumerable<ModuleInfo> pageModules, string primary)
        {
            int.TryParse(primary, out var primaryId);
            return pageModules
                .Where(m => !m.IsDeleted && m.DesktopModule?.ModuleName == "DotNetNuke.Modules.MyAccount")
                .OrderByDescending(m => m.TabModuleID == primaryId)
                .ThenBy(m => m.ModuleOrder)
                .ThenBy(m => m.TabModuleID);
        }
    }
}
