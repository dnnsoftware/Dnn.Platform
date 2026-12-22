<%@ Control Language="C#" AutoEventWireup="false" Inherits="DotNetNuke.Modules.MyAccount.AccountSettings" %>
<%@ Register TagPrefix="dnn" Namespace="DotNetNuke.Web.Client.ClientResourceManagement" Assembly="DotNetNuke.Web.Client" %>
<dnn:DnnCssInclude runat="server" FilePath="~/DesktopModules/MyAccount/module.css" />
<dnn:DnnJsInclude runat="server" FilePath="~/DesktopModules/MyAccount/settings.js" />
<div class="myAccount-settings">
    <asp:Panel runat="server" ID="PrimaryPlacementPanel" CssClass="myAccount-setting" Visible="false">
        <asp:Label runat="server" AssociatedControlID="PrimaryPlacement" resourcekey="PrimaryPlacement" />
        <p><%: LocalizeText("PrimaryPlacementHelp") %></p>
        <asp:DropDownList runat="server" ID="PrimaryPlacement" />
    </asp:Panel>
    <fieldset class="myAccount-setting">
        <legend><%: LocalizeText("Sections") %></legend>
        <p><%: LocalizeText("SectionHelp") %></p>
        <asp:CheckBoxList runat="server" ID="SectionList" RepeatLayout="UnorderedList" CssClass="myAccount-options" />
    </fieldset>
    <fieldset class="myAccount-setting">
        <legend><%: LocalizeText("Display") %></legend>
        <p><%: LocalizeText("DisplayHelp") %></p>
        <asp:RadioButtonList runat="server" ID="Presentation" RepeatLayout="UnorderedList" CssClass="myAccount-options" />
    </fieldset>
    <asp:Panel runat="server" ID="LayoutPanel" CssClass="myAccount-setting">
        <asp:Label runat="server" AssociatedControlID="Layouts" resourcekey="Layout" />
        <p><%: LocalizeText("LayoutHelp") %></p>
        <asp:DropDownList runat="server" ID="Layouts" />
    </asp:Panel>
    <details class="myAccount-setting myAccount-groupSettings">
        <summary><%: LocalizeText("Groups") %></summary>
        <asp:HiddenField runat="server" ID="GroupOrder" />
        <asp:PlaceHolder runat="server" ID="GroupControls">
            <p><%: LocalizeText("GroupHelp") %></p>
            <input type="hidden" name="<%: ShownGroupName %>" value="" />
            <table class="myAccount-groupTable" aria-label="<%: LocalizeText("Groups") %>">
                <colgroup><col /><col class="myAccount-showColumn" /><col class="myAccount-moveColumn" span="2" /></colgroup>
                <thead><tr>
                    <th scope="col"><%: LocalizeText("GroupName") %></th>
                    <th scope="col"><%: LocalizeText("GroupShown") %></th>
                    <th colspan="2"><%: LocalizeText("GroupOrderHeading") %></th>
                </tr></thead>
                <tbody class="myAccount-groupRows">
                <asp:Repeater runat="server" ID="GroupList" EnableViewState="false">
                    <ItemTemplate>
                        <tr data-group="<%#: Eval("Name") %>" data-site-index="<%#: Eval("SiteIndex") %>">
                            <th scope="row"><div class="myAccount-groupIdentity">
                                <span class="myAccount-groupGrip" aria-hidden="true"></span>
                                <span class="myAccount-groupName"><%#: Eval("Label") %></span>
                            </div></th>
                            <td><input type="checkbox" name="<%#: ShownGroupName %>" value="<%#: Server.UrlEncode((string)Eval("Name")) %>"
                                <%# (bool)Eval("Shown") ? "checked" : string.Empty %> aria-label="<%#: string.Format(LocalizeText("ShowGroup"), Eval("Label")) %>" /></td>
                            <td><button type="button" data-move="up" aria-label="<%#: string.Format(LocalizeText("MoveUp"), Eval("Label")) %>">↑</button></td>
                            <td><button type="button" data-move="down" aria-label="<%#: string.Format(LocalizeText("MoveDown"), Eval("Label")) %>">↓</button></td>
                        </tr>
                    </ItemTemplate>
                </asp:Repeater>
                </tbody>
            </table>
            <button type="button" class="myAccount-groupReset"><%: LocalizeText("SiteOrder") %></button>
            <span class="myAccount-groupStatus" role="status" data-moved="<%: LocalizeText("GroupMoved") %>"
                  data-reset="<%: LocalizeText("GroupReset") %>"></span>
        </asp:PlaceHolder>
        <asp:PlaceHolder runat="server" ID="NoGroups"><p><%: LocalizeText("NoGroups") %></p></asp:PlaceHolder>
    </details>
    <asp:CustomValidator runat="server" ID="ValidLayout" Display="Dynamic" EnableClientScript="false" CssClass="dnnFormMessage dnnFormError" />
</div>
