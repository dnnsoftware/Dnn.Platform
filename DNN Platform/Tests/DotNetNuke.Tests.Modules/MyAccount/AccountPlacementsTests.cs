// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Tests.Modules.MyAccount
{
    using System.Linq;

    using DotNetNuke.Entities.Modules;
    using DotNetNuke.Modules.MyAccount;
    using NUnit.Framework;

    [TestFixture]
    public class AccountPlacementsTests
    {
        [TestCase("23", 23, 21, 22)]
        [TestCase(null, 21, 22, 23)]
        [TestCase("99", 21, 22, 23)]
        [TestCase("24", 21, 22, 23)]
        [TestCase("25", 21, 22, 23)]
        public void OrdersOnlyMyAccountPlacementsOnThePage(string primary, int first, int second, int third)
        {
            var deleted = Placement(24, 0);
            deleted.IsDeleted = true;
            var otherModule = Placement(25, 0);
            otherModule.DesktopModule.ModuleName = "OtherModule";
            var page = new[] { deleted, otherModule, Placement(23, 3), Placement(22, 1), Placement(21, 1) };

            var placements = AccountPlacements.InPreferenceOrder(page, primary);

            Assert.That(placements.Select(m => m.TabModuleID), Is.EqualTo(new[] { first, second, third }));
        }

        private static ModuleInfo Placement(int id, int order)
        {
            var placement = new ModuleInfo { TabModuleID = id, ModuleOrder = order, DesktopModuleID = -1 };
            placement.DesktopModule.ModuleName = "DotNetNuke.Modules.MyAccount";
            return placement;
        }
    }
}
