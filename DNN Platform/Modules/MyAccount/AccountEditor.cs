// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Web;
    using System.Web.UI;
    using System.Web.UI.WebControls;

    using DotNetNuke.Entities.Profile;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Modules.Admin.Users;
    using DotNetNuke.Services.Localization;
    using DotNetNuke.UI.WebControls;

    /// <summary>Hosts DNN's account controls in the sections enabled for this placement.</summary>
    public class AccountEditor : EditUser
    {
        /// <summary>Core resource file for profile property and group labels.</summary>
        internal const string ProfileResources = CoreResources + "Profile.ascx.resx";
        private const string CoreResources = "~/DesktopModules/Admin/Security/App_LocalResources/";
        private AccountLayout layout;
        private string[] sections;
        private bool profileGroupsHidden;

        /// <summary>Initializes a new instance of the <see cref="AccountEditor"/> class for the current member.</summary>
        public AccountEditor()
            : base(null, null, null, null, null, null, null)
        {
        }

        /// <summary>Gets the file picker filter derived from DNN's configured image types.</summary>
        protected string PhotoAccept => string.Join(",", DotNetNuke.Common.Globals.ImageFileTypes.Split(',').Select(extension => "." + extension.Trim().TrimStart('.')));

        /// <summary>Gets the current member's avatar URL.</summary>
        protected string AvatarUrl => UserController.GetProfileAvatarAbsoluteUrl(this.PortalId, this.UserInfo, 96, 96, true);

        /// <summary>Places saved group names first and appends newly available groups in site order.</summary>
        /// <param name="available">Profile categories currently defined on the site.</param>
        /// <param name="order">Newline-separated group order saved for the placement.</param>
        /// <returns>Each available category in display order.</returns>
        internal static IEnumerable<string> OrderedGroups(IEnumerable<string> available, string order)
        {
            var preferred = (order ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return preferred.Select(name => name.Trim()).Intersect(available).Union(available);
        }

        /// <summary>Reads the group names hidden for this placement.</summary>
        /// <param name="setting">Newline-separated group names saved for the placement.</param>
        /// <returns>The set of hidden profile categories.</returns>
        internal static HashSet<string> HiddenGroups(string setting) =>
            new HashSet<string>((setting ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

        /// <summary>Gets a localized label from the module resources.</summary>
        /// <param name="name">Resource key for the label.</param>
        /// <returns>The localized text.</returns>
        protected string SectionLabel(string name) => Localization.GetString(name, AccountLayout.Resources);

        /// <inheritdoc />
        protected override void OnInit(EventArgs e)
        {
            this.User = this.PortalSettings.UserInfo;
            this.LocalResourceFile = CoreResources + "EditUser.ascx.resx";
            var enabled = ((string)this.Settings["AccountSections"] ?? string.Join(",", AccountLayout.Sections)).Split(',');
            this.layout = this.ReadLayout(enabled);
            this.sections = this.layout.SectionOrder.Where(enabled.Contains).ToArray();
            foreach (var section in AccountLayout.Sections)
            {
                this.SectionControl(section).Visible = this.sections.Contains(section);
            }

            var groupOrder = (string)this.Settings["ProfileGroupOrder"];
            var hidden = HiddenGroups((string)this.Settings["HiddenProfileGroups"]);
            if (!string.IsNullOrWhiteSpace(groupOrder) || hidden.Count != 0)
            {
                var editor = (ProfileEditorControl)this.ctlProfile.FindControl("ProfileProperties");
                editor.DataBinding += (sender, args) =>
                {
                    var fields = ((ProfilePropertyDefinitionCollection)editor.DataSource).Cast<ProfilePropertyDefinition>()
                        .Where(p => !hidden.Contains(p.PropertyCategory)).ToLookup(p => p.PropertyCategory);
                    var ordered = new ProfilePropertyDefinitionCollection();
                    foreach (var name in OrderedGroups(fields.Select(group => group.Key), groupOrder))
                    {
                        foreach (var property in fields[name])
                        {
                            ordered.Add(property);
                        }
                    }

                    editor.DataSource = ordered;
                    this.profileGroupsHidden = hidden.Count != 0 && !ordered.Cast<ProfilePropertyDefinition>().Any(p => p.Visible);
                };
            }

            base.OnInit(e);
            this.UserSubscriptions.ModuleContext = this.ModuleContext;
            this.ctlProfile.LocalResourceFile = ProfileResources;
            this.ctlPassword.LocalResourceFile = CoreResources + "Password.ascx.resx";
            this.ctlMembership.LocalResourceFile = CoreResources + "Membership.ascx.resx";
            this.ctlServices.LocalResourceFile = CoreResources + "MemberServices.ascx.resx";
        }

        /// <inheritdoc />
        protected override void OnPreRender(EventArgs e)
        {
            base.OnPreRender(e);
            this.cmdUpdate.Text = this.SectionLabel("SaveAccount");
            var confirm = this.LocalizeText("UnregisterUser");
            if (this.PortalSettings.DataConsentActive)
            {
                var key = this.PortalSettings.DataConsentUserDeleteAction.ToString();
                if (key == "Manual" || key == "DelayedHardDelete" || key == "HardDelete")
                {
                    confirm = Localization.GetString((key == "Manual" ? "ManualDelete" : key) + ".Confirm", CoreResources + "DataConsent.ascx.resx");
                }
            }

            this.cmdDelete.OnClientClick = "return window.confirm(" + HttpUtility.JavaScriptStringEncode(confirm, true) + ");";
            if (this.sections.Contains("communications"))
            {
                var panel = (Panel)this.FindControl("SubscriptionsPanel");
                panel.Attributes["data-empty-subscriptions"] = this.SectionLabel("EmptySubscriptions");
                panel.Attributes["data-subscriptions"] = this.UserSubscriptions.GetSettingsAsJson();
            }

            this.VanityUrlPanel.Attributes["data-error"] = this.LocalizeText("ErrorDialogMessage");
            this.VanityUrlTextBox.Attributes["aria-label"] = this.LocalizeText("VanityUrlLabel");
            this.VanityUrlPanel.Visible = this.ShowVanityUrl;
            this.VanityUrl.Visible = !this.ShowVanityUrl;
            this.VanityUrlPanel.Attributes["data-module"] = this.ModuleId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <inheritdoc />
        protected override void Render(HtmlTextWriter writer)
        {
            var display = this.sections.Length == 1 ? "single" :
                (string)this.Settings["AccountPresentation"] == "accordion" ? "accordion" : "tabs";
            writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount");
            writer.AddAttribute("data-display", display);
            writer.RenderBeginTag(HtmlTextWriterTag.Div);
            this.FindControl("SelectedSection").RenderControl(writer);
            if (display == "tabs" && !this.layout.HasNavigation && !this.layout.HasTemplatePanels)
            {
                this.RenderNavigation(writer);
            }

            this.layout.Render(writer, name =>
            {
                if (name == "navigation" && display == "tabs")
                {
                    this.RenderNavigation(writer);
                }
                else if (name == "title" && display != "single")
                {
                    writer.RenderBeginTag(HtmlTextWriterTag.H2);
                    writer.WriteEncodedText(this.SectionLabel("Title"));
                    writer.RenderEndTag();
                }
                else if (name == "summary" || name == "photo")
                {
                    this.SectionControl(name).RenderControl(writer);
                }
                else if (name.StartsWith(AccountLayout.BodyPrefix, StringComparison.Ordinal))
                {
                    this.RenderSectionBody(writer, name.Substring(AccountLayout.BodyPrefix.Length));
                }
                else if (this.sections.Contains(name))
                {
                    var id = this.SectionId(name);
                    writer.AddAttribute(HtmlTextWriterAttribute.Id, id);
                    writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount-panel");
                    writer.RenderBeginTag("section");
                    writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount-heading");
                    writer.RenderBeginTag(HtmlTextWriterTag.H3);
                    writer.WriteEncodedText(this.SectionLabel(name));
                    writer.RenderEndTag();
                    writer.AddAttribute(HtmlTextWriterAttribute.Id, id + "-body");
                    writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount-body");
                    writer.RenderBeginTag(HtmlTextWriterTag.Div);
                    this.RenderSectionBody(writer, name);
                    writer.RenderEndTag();
                    writer.RenderEndTag();
                }
            });
            writer.RenderEndTag();
        }

        private AccountLayout ReadLayout(string[] enabled)
        {
            var choice = (string)this.Settings["AccountLayout"];
            var modulePath = this.Server.MapPath("~/DesktopModules/MyAccount");
            if (choice?.StartsWith(AccountLayout.RazorPrefix, StringComparison.Ordinal) == true)
            {
                try
                {
                    if (AccountLayout.RazorFiles(modulePath, this.PortalId).TryGetValue(choice, out var path))
                    {
                        return AccountRazor.Render(path, this.PortalId, this.TabModuleId, enabled, (string)this.Settings["AccountPresentation"]);
                    }
                }
                catch (Exception ex)
                {
                    DotNetNuke.Services.Exceptions.Exceptions.LogException(ex);
                }

                // A portal's HTML override may omit a section targeted by an account link.
                return AccountLayout.FromFile(System.IO.Path.Combine(modulePath, "Templates", AccountLayout.DefaultName));
            }

            return AccountLayout.ReadSlots(choice, modulePath, this.PortalSettings.HomeDirectoryMapPath);
        }

        private string SectionId(string name) => AccountRazor.SectionId(this.TabModuleId, name);

        private void RenderSectionBody(HtmlTextWriter writer, string name)
        {
            var emptyProfile = name == "profile" && this.profileGroupsHidden;
            writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount-description");
            writer.RenderBeginTag(HtmlTextWriterTag.P);
            writer.WriteEncodedText(this.SectionLabel(emptyProfile ? "NoVisibleProfileGroups" : name + "Help"));
            writer.RenderEndTag();
            if (!emptyProfile)
            {
                this.SectionControl(name).RenderControl(writer);
            }
        }

        private void RenderNavigation(HtmlTextWriter writer)
        {
            writer.AddAttribute(HtmlTextWriterAttribute.Class, "myAccount-navigation");
            writer.AddAttribute("aria-label", this.SectionLabel("Navigation"));
            writer.RenderBeginTag("nav");
            foreach (var section in this.sections)
            {
                var id = this.SectionId(section);
                writer.AddAttribute(HtmlTextWriterAttribute.Id, id + "-tab");
                writer.AddAttribute(HtmlTextWriterAttribute.Href, "#" + id);
                writer.RenderBeginTag(HtmlTextWriterTag.A);
                writer.WriteEncodedText(this.SectionLabel(section));
                writer.RenderEndTag();
            }

            writer.RenderEndTag();
        }

        private Control SectionControl(string section)
        {
            return section == "profile" ? this.dnnProfileDetails : this.FindControl(section);
        }
    }
}
