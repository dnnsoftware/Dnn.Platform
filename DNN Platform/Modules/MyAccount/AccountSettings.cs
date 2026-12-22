// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Modules.MyAccount
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Web;
    using System.Web.UI.WebControls;
    using System.Xml;

    using DotNetNuke.Entities.Modules;
    using DotNetNuke.Entities.Profile;
    using DotNetNuke.Entities.Tabs;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Security.Permissions;
    using DotNetNuke.Services.Localization;

    /// <summary>Configures the sections, profile groups and layout for one module placement.</summary>
    public partial class AccountSettings : ModuleSettingsBase
    {
        /// <summary>Gets the placement-specific form name shared by the profile group checkboxes.</summary>
        protected string ShownGroupName => this.UniqueID + "$ShownGroup";

        private string SelectedLayout => this.LayoutPanel.Visible ? this.Layouts.SelectedValue : AccountLayout.DefaultName;

        private bool CanSetPrimaryPlacement => this.PortalSettings.ActiveTab is TabInfo tab
            && tab.TabID == this.TabId && tab.PortalID == this.PortalId && TabPermissionController.CanManagePage(tab);

        /// <inheritdoc />
        public override void LoadSettings()
        {
            if (this.IsPostBack)
            {
                return;
            }

            this.LoadPrimaryPlacement();
            var modulePath = this.Server.MapPath("~/DesktopModules/MyAccount");
            var files = AccountLayout.Files(modulePath, this.PortalSettings.HomeDirectoryMapPath);
            var enabled = ((string)this.TabModuleSettings["AccountSections"] ?? string.Join(",", AccountLayout.Sections)).Split(',');
            foreach (var name in AccountLayout.Sections)
            {
                this.SectionList.Items.Add(new ListItem(Localization.GetString(name, AccountLayout.Resources), name) { Selected = enabled.Contains(name) });
            }

            this.Presentation.Items.Add(new ListItem(this.LocalizeText("Tabs"), "tabs"));
            this.Presentation.Items.Add(new ListItem(this.LocalizeText("Accordion"), "accordion"));
            this.Presentation.SelectedValue = (string)this.TabModuleSettings["AccountPresentation"] == "accordion" ? "accordion" : "tabs";

            foreach (var name in files.Keys)
            {
                var label = string.Equals(name, AccountLayout.DefaultName, StringComparison.OrdinalIgnoreCase) ? this.LocalizeText("StandardLayout") : name;
                this.Layouts.Items.Add(new ListItem(label, name));
            }

            foreach (var view in AccountLayout.RazorFiles(modulePath, this.PortalId))
            {
                if (string.Equals(view.Key, AccountLayout.SharedRazorPrefix + "Compact", StringComparison.OrdinalIgnoreCase))
                {
                    this.Layouts.Items.Add(new ListItem(this.LocalizeText("CompactLayout"), view.Key));
                    continue;
                }

                var shared = view.Key.StartsWith(AccountLayout.SharedRazorPrefix, StringComparison.Ordinal);
                var name = Path.GetFileNameWithoutExtension(view.Value).Substring(1);
                var format = this.LocalizeText(shared ? "SharedRazor" : "SiteRazor");
                this.Layouts.Items.Add(new ListItem(string.Format(CultureInfo.CurrentCulture, format, name), view.Key));
            }

            this.LayoutPanel.Visible = this.Layouts.Items.Count > 1;
            var selected = (string)this.TabModuleSettings["AccountLayout"] ?? AccountLayout.DefaultName;
            this.Layouts.SelectedValue = this.Layouts.Items.FindByValue(selected) == null ? AccountLayout.DefaultName : selected;
        }

        /// <inheritdoc />
        public override void UpdateSettings()
        {
            if (!this.HasValidLayout())
            {
                return;
            }

            var modules = ModuleController.Instance;
            modules.UpdateTabModuleSetting(this.TabModuleId, "AccountSections", string.Join(",", this.SelectedSections()));
            modules.UpdateTabModuleSetting(this.TabModuleId, "AccountPresentation", this.Presentation.SelectedValue);
            modules.UpdateTabModuleSetting(this.TabModuleId, "AccountLayout", this.SelectedLayout);

            if (!string.IsNullOrEmpty(this.GroupOrder.Value))
            {
                var groups = this.GetSiteGroups();
                var ordered = AccountEditor.OrderedGroups(groups, HttpUtility.UrlDecode(this.GroupOrder.Value)).ToArray();
                var value = ordered.SequenceEqual(groups) ? string.Empty : string.Join("\n", ordered);
                modules.UpdateTabModuleSetting(this.TabModuleId, "ProfileGroupOrder", value);
            }

            var previous = AccountEditor.HiddenGroups((string)this.TabModuleSettings["HiddenProfileGroups"]);
            var hidden = this.GetHiddenGroups(previous);
            if (!hidden.SetEquals(previous))
            {
                var value = string.Join("\n", this.GetSiteGroups().Where(hidden.Contains));
                modules.UpdateTabModuleSetting(this.TabModuleId, "HiddenProfileGroups", value);
            }

            this.SavePrimaryPlacement();
        }

        /// <inheritdoc />
        protected override void OnInit(EventArgs e)
        {
            base.OnInit(e);
            this.ValidLayout.Text = this.LocalizeText("Validation");
            this.ValidLayout.ServerValidate += (sender, args) => args.IsValid = this.HasValidLayout();
        }

        /// <inheritdoc />
        protected override void OnPreRender(EventArgs e)
        {
            base.OnPreRender(e);
            var groups = this.GetSiteGroups();
            var preferred = string.IsNullOrEmpty(this.GroupOrder.Value)
                ? (string)this.TabModuleSettings["ProfileGroupOrder"] : HttpUtility.UrlDecode(this.GroupOrder.Value);
            var saved = AccountEditor.HiddenGroups((string)this.TabModuleSettings["HiddenProfileGroups"]);
            var hidden = this.GetHiddenGroups(saved);
            this.ViewState["ShownProfileGroups"] = groups.Except(saved).ToArray();
            this.GroupControls.Visible = groups.Count > 0;
            this.NoGroups.Visible = groups.Count == 0;
            this.GroupList.DataSource = AccountEditor.OrderedGroups(groups, preferred).Select(name =>
            {
                var label = Localization.GetString("ProfileProperties_" + name + ".Header", AccountEditor.ProfileResources);
                return new { Name = name, Label = string.IsNullOrEmpty(label) ? name : label, SiteIndex = groups.IndexOf(name), Shown = !hidden.Contains(name) };
            });
            this.GroupList.DataBind();
        }

        private void LoadPrimaryPlacement()
        {
            if (!this.CanSetPrimaryPlacement)
            {
                return;
            }

            var placements = AccountPlacements.InPreferenceOrder(ModuleController.Instance.GetTabModules(this.TabId).Values, null).ToList();
            if (placements.Count < 2)
            {
                return;
            }

            this.PrimaryPlacementPanel.Visible = true;
            this.PrimaryPlacement.Items.Add(new ListItem(this.LocalizeText("PrimaryAutomatic"), string.Empty));
            foreach (var placement in placements)
            {
                var format = this.LocalizeText(placement.TabModuleID == this.TabModuleId ? "CurrentPlacementOption" : "PlacementOption");
                var text = string.Format(CultureInfo.CurrentCulture, format, placement.ModuleTitle, placement.PaneName, placement.TabModuleID);
                this.PrimaryPlacement.Items.Add(new ListItem(text, placement.TabModuleID.ToString(CultureInfo.InvariantCulture)));
            }

            var primary = TabController.Instance.GetTabSettings(this.TabId)[AccountPlacements.PrimarySetting] as string;
            this.PrimaryPlacement.SelectedValue = this.PrimaryPlacement.Items.FindByValue(primary) == null ? string.Empty : primary;
            this.ViewState[AccountPlacements.PrimarySetting] = this.PrimaryPlacement.SelectedValue;
        }

        private void SavePrimaryPlacement()
        {
            var selected = this.PrimaryPlacement.SelectedValue;
            if (this.ViewState[AccountPlacements.PrimarySetting] is not string original || selected == original || !this.CanSetPrimaryPlacement)
            {
                return;
            }

            if (string.IsNullOrEmpty(selected))
            {
                TabController.Instance.DeleteTabSetting(this.TabId, AccountPlacements.PrimarySetting);
            }
            else if (int.TryParse(selected, out var selectedId)
                && AccountPlacements.InPreferenceOrder(ModuleController.Instance.GetTabModules(this.TabId).Values, null).Any(m => m.TabModuleID == selectedId))
            {
                TabController.Instance.UpdateTabSetting(this.TabId, AccountPlacements.PrimarySetting, selected);
            }
        }

        private HashSet<string> GetHiddenGroups(HashSet<string> saved)
        {
            var hidden = new HashSet<string>(saved, StringComparer.Ordinal);
            var posted = this.Request.Form.GetValues(this.ShownGroupName);
            if (posted != null && this.ViewState["ShownProfileGroups"] is string[] original)
            {
                var shown = posted.Where(value => value.Length > 0).Select(value => HttpUtility.UrlDecode(value)).ToArray();
                hidden.UnionWith(original.Except(shown));
                hidden.ExceptWith(shown.Except(original));
            }

            return hidden;
        }

        private List<string> GetSiteGroups()
        {
            var profile = new UserProfile();
            profile.InitialiseProfile(this.PortalId, false);
            return profile.ProfileProperties.Cast<ProfilePropertyDefinition>().Select(p => p.PropertyCategory)
                .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToList();
        }

        private IEnumerable<string> SelectedSections()
        {
            return this.SectionList.Items.Cast<ListItem>().Where(i => i.Selected).Select(i => i.Value);
        }

        private bool HasValidLayout()
        {
            var sections = this.SelectedSections().ToArray();
            if (sections.Length == 0)
            {
                return false;
            }

            var choice = this.SelectedLayout;
            var modulePath = this.Server.MapPath("~/DesktopModules/MyAccount");
            try
            {
                if (choice.StartsWith(AccountLayout.RazorPrefix, StringComparison.Ordinal))
                {
                    // Only the member view runs Razor. Recheck the deployed files on postback.
                    return AccountLayout.RazorFiles(modulePath, this.PortalId).ContainsKey(choice);
                }

                var files = AccountLayout.Files(modulePath, this.PortalSettings.HomeDirectoryMapPath);
                return files.TryGetValue(choice, out var path) && AccountLayout.FromFile(path).SectionOrder.Intersect(sections).Any();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is XmlException)
            {
                DotNetNuke.Services.Exceptions.Exceptions.LogException(ex);
                return false;
            }
        }
    }
}
