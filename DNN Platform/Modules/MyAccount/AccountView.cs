// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System;
    using System.Web.UI.WebControls;

    using DotNetNuke.Entities.Modules;

    /// <summary>Loads the account editor for the signed-in member.</summary>
    public class AccountView : PortalModuleBase
    {
        /// <inheritdoc />
        protected override void OnInit(EventArgs e)
        {
            base.OnInit(e);
            this.ModuleConfiguration.CacheTime = 0;
            this.Response.Cache.SetNoStore();
            if (!this.Request.IsAuthenticated || this.UserId < 0)
            {
                this.Controls.Add(new Literal { Text = this.LocalizeText("SignIn"), Mode = LiteralMode.Encode });
                return;
            }

            var editor = (AccountEditor)this.LoadControl("~/DesktopModules/MyAccount/Editor.ascx");
            editor.ID = "AccountEditor";
            editor.ModuleConfiguration = this.ModuleConfiguration;
            editor.User = this.UserInfo;
            this.Controls.Add(editor);
        }
    }
}
