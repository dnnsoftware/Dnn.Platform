<%@ Control Language="C#" AutoEventWireup="false" Inherits="DotNetNuke.Modules.MyAccount.AccountEditor" %>
<%@ Register TagPrefix="dnn" TagName="Label" Src="~/controls/LabelControl.ascx" %>
<%@ Register TagPrefix="dnn" TagName="Membership" Src="~/DesktopModules/Admin/Security/Membership.ascx" %>
<%@ Register TagPrefix="dnn" TagName="Password" Src="~/DesktopModules/Admin/Security/Password.ascx" %>
<%@ Register TagPrefix="dnn" TagName="Profile" Src="~/DesktopModules/Admin/Security/Profile.ascx" %>
<%@ Register TagPrefix="dnn" TagName="MemberServices" Src="~/DesktopModules/Admin/Security/MemberServices.ascx" %>
<%@ Register TagPrefix="dnn" Assembly="DotNetNuke.Web" Namespace="DotNetNuke.Web.UI.WebControls" %>
<%@ Register TagPrefix="dnn" Namespace="DotNetNuke.Web.Client.ClientResourceManagement" Assembly="DotNetNuke.Web.Client" %>
<%@ Register TagPrefix="dnn" TagName="UserSubscriptions" Src="~/DesktopModules/CoreMessaging/Subscriptions.ascx" %>

<asp:HiddenField ID="SelectedSection" runat="server" />
<asp:Panel ID="Photo" runat="server"><img class="myAccount-photo" src="<%: AvatarUrl %>" alt="" /></asp:Panel>
<asp:Panel ID="Summary" runat="server" CssClass="myAccount-summary">
    <strong><%: UserInfo.DisplayName %></strong><span><%: UserInfo.Email %></span>
</asp:Panel>
<div id="adminTabNav" runat="server" visible="false"></div>
<section id="Account" runat="server" class="myAccount-section">
    <div class="dnnForm">
        <dnn:DnnFormEditor id="userForm" runat="Server" FormMode="Short">
            <Items>
                <dnn:DnnFormLiteralItem ID="userNameReadOnly" runat="server" DataField="Username" />
                <dnn:DnnFormTextBoxItem ID="displayName" runat="server" DataField="DisplayName" Required="true" />
                <dnn:DnnFormTextBoxItem ID="email" runat="server" DataField="Email" Required="true" />
            </Items>
        </dnn:DnnFormEditor>
        <asp:Panel class="dnnFormItem" ID="VanityUrlRow" runat="server" Visible="False" ViewStateMode="Disabled">
            <dnn:Label ID="VanityUrlLabel" runat="server" ResourceKey="VanityUrlLabel" />
            <asp:Label runat="server" ID="VanityUrl" />
            <div class="dnnFormGroup" id="VanityUrlPanel" runat="Server">
                <asp:Label runat="server" ID="VanityUrlHeader" CssClass="NormalBold" resourcekey="VanityUrlHeader"/>
                <div>
                    <asp:Label runat="server" ID="VanityUrlAlias" />
                    <asp:TextBox CssClass="dnnUserVanityUrl" runat="server" ID="VanityUrlTextBox" />
                    <a class="myAccount-updateVanity dnnSecondaryAction" href="#"><%: SectionLabel("SetProfileLink") %></a>
                </div>
            </div>
        </asp:Panel>
    </div>
    <div id="actionsRow" runat="server" class="dnnActions">
        <asp:LinkButton id="cmdUpdate" runat="server" CssClass="dnnPrimaryAction" />
        <asp:LinkButton id="cmdDelete" runat="server" CssClass="dnnSecondaryAction" resourcekey="cmdDelete" />
    </div>
    <details class="myAccount-membership">
        <summary><%: SectionLabel("Membership") %></summary>
        <dnn:Membership id="ctlMembership" runat="server" />
    </details>
</section>
<asp:Panel id="dnnProfileDetails" runat="server" CssClass="myAccount-section">
    <div data-visible-to="<%: SectionLabel("VisibleTo") %>"
         data-photo-upload="<%: SectionLabel("PhotoUpload") %>" data-photo-drop="<%: SectionLabel("PhotoDrop") %>"
         data-photo-empty="<%: SectionLabel("PhotoEmpty") %>" data-photo-library="<%: SectionLabel("PhotoLibrary") %>"
         data-photo-ready="<%: SectionLabel("PhotoReady") %>" data-photo-busy="<%: SectionLabel("PhotoBusy") %>"
         data-photo-failed="<%: SectionLabel("PhotoFailed") %>" data-photo-single="<%: SectionLabel("PhotoSingle") %>"
         data-photo-accept="<%: PhotoAccept %>">
        <dnn:Profile id="ctlProfile" runat="server" />
    </div>
</asp:Panel>
<section id="Security" runat="server" class="myAccount-section">
    <dnn:Password id="ctlPassword" runat="server" />
</section>
<section id="Communications" runat="server" class="myAccount-section myAccount-communications">
    <asp:Panel id="SubscriptionsPanel" runat="server">
        <dnn:UserSubscriptions id="UserSubscriptions" runat="server" LocalResourceFile="~/DesktopModules/CoreMessaging/App_LocalResources/View.ascx.resx" />
    </asp:Panel>
    <span id="servicesTab" runat="server" visible="false"></span>
    <div id="dnnServicesDetails" runat="server">
        <dnn:MemberServices id="ctlServices" runat="server" />
    </div>
</section>
