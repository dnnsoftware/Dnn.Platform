// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System.Web.UI.WebControls;

    public partial class AccountSettings
    {
        protected Panel PrimaryPlacementPanel;
        protected DropDownList PrimaryPlacement;
        protected CheckBoxList SectionList;
        protected RadioButtonList Presentation;
        protected Panel LayoutPanel;
        protected DropDownList Layouts;
        protected HiddenField GroupOrder;
        protected Repeater GroupList;
        protected PlaceHolder GroupControls;
        protected PlaceHolder NoGroups;
        protected CustomValidator ValidLayout;
    }
}
