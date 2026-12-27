<%@ Control Language="C#" AutoEventWireup="false" Inherits="DotNetNuke.Modules.Admin.Authentication.Login" Codebehind="Login.ascx.cs" %>
<%@ Register TagPrefix="dnn" Assembly="DotNetNuke.WebControls" Namespace="DotNetNuke.UI.WebControls" %>
<%@ Register TagPrefix="dnn" Assembly="DotNetNuke" Namespace="DotNetNuke.UI.WebControls"%>
<%@ Register TagPrefix="dnn" TagName="Label" Src="~/controls/LabelControl.ascx" %>
<%@ Register TagPrefix="dnn" TagName="Profile" Src="~/DesktopModules/Admin/Security/Profile.ascx" %>
<%@ Register TagPrefix="dnn" TagName="Password" Src="~/DesktopModules/Admin/Security/Password.ascx" %>
<%@ Register TagPrefix="dnn" TagName="User" Src="~/DesktopModules/Admin/Security/User.ascx" %>
<%@ Register TagPrefix="dnn" TagName="DataConsent" Src="~/DesktopModules/Admin/Security/DataConsent.ascx" %>
<div class="dnnForm dnnLogin dnnClear">
    <asp:panel id="pnlLogin" runat="server" Visible="false">
        <div class="loginContent">
            <dnn:DNNTabStrip ID="tsLogin" runat="server" TabRenderMode="All" CssTabContainer="LoginTabGroup" CssContentContainer="LoginContainerGroup" DefaultContainerCssClass="LoginContainer" DefaultLabel-CssClass="LoginTab" DefaultLabel-CssClassHover="LoginTabHover" DefaultLabel-CssClassSelected="LoginTabSelected" visible="false" />
            <asp:Panel ID="pnlLoginContainer" runat="server" CssClass="LoginPanel" Visible="false" />
            <asp:PlaceHolder ID="pnlSocialRegistration" runat="server" Visible="false">
                <div class="dnnSocialRegistration">
                    <div id="socialControls">
                        <ul class="buttonList">
                            <asp:PlaceHolder ID="socialLoginControls" runat="server"/>
                        </ul>
                    </div>
                </div>
            </asp:PlaceHolder>
        </div>
    </asp:panel>
    <asp:Panel ID="pnlAssociate" runat="Server" Visible="false">
        <div class="associateContent">
            <h2><asp:label id="lblAuthenticatedTitle" runat="server" resourcekey="AuthenticatedTitle" /></h2>
            <div>
                <asp:label id="lblAuthenticatedHelp" runat="server" resourcekey="AuthenticatedHelp" />
            </div>
            <div class="dnnFormItem">
                <dnn:label id="plType" controlname="lblType" runat="server" />
                <asp:label id="lblType" runat="server" />
            </div>
            <div class="dnnFormItem">
                <dnn:label id="plToken" controlname="lblToken" runat="server" />
                <asp:label id="lblToken" runat="server" />
            </div>
            <div class="dnnFormItem">
                <asp:label id="lblAssociateTitle" runat="server" resourcekey="AssociateTitle" />
                <asp:label id="lblAssociateHelp" runat="server" resourcekey="AssociateHelp" />
            </div>
            <div class="dnnFormItem">
                <dnn:label id="plUsername" controlname="txtUsername" runat="server" resourcekey="Username" />
                <asp:textbox id="txtUsername" runat="server" />
            </div>
            <div class="dnnFormItem" id="divCaptcha" runat="server">
                <dnn:label id="plCaptcha" controlname="ctlCaptcha" runat="server" resourcekey="Captcha" />
                <dnn:captchacontrol id="ctlCaptcha" captchawidth="120" captchaheight="40" runat="server" errorstyle-cssclass="dnnFormMessage dnnFormError" />
            </div>
            <div class="dnnFormItem">
                <dnn:label id="plPassword" controlname="txtPassword" runat="server" resourcekey="Password" />
                <asp:textbox id="txtPassword" textmode="password" runat="server" />
            </div>
            <ul class="dnnActions dnnClear">
                <li><asp:LinkButton id="cmdAssociate" resourcekey="cmdAssociate" cssclass="dnnSecondaryAction" runat="server" CausesValidation="false" /></li>
            </ul>
        </div>
    </asp:Panel>
    <asp:Panel ID="pnlRegister" runat="Server" Visible="false">
        <div class="registerContent">
            <h2><asp:label id="lblRegisterTitle" runat="server" resourcekey="RegisterTitle" /></h2>
            <div class="dnnFormMessage dnnFormHelpContent">
                <asp:label id="lblRegisterHelp" runat="server" />
            </div>
            <div>
                <dnn:user id="ctlUser" runat="Server" />
            </div>
            <ul class="dnnActions dnnClear">
                <li><asp:LinkButton id="cmdCreateUser" runat="server" CssClass="dnnSecondaryAction" /></li>
            </ul>
        </div>
    </asp:Panel>
    <asp:panel id="pnlPassword" runat="server" visible="false">
        <dnn:password id="ctlPassword" runat="server" />
        <asp:panel ID="pnlProceed" runat="Server" Visible="false">
            <dnn:commandbutton cssClass="dnnSecondaryAction" id="cmdProceed" runat="server" resourcekey="cmdProceed"  IconKey="Rt" />
        </asp:panel>
    </asp:panel>
    <asp:panel id="pnlProfile" runat="server" visible="false">
        <dnn:profile id="ctlProfile" runat="server" />
    </asp:panel>
    <asp:panel id="pnlDataConsent" runat="server" visible="false">
        <dnn:DataConsent id="ctlDataConsent" runat="server" />
    </asp:panel>
    <asp:panel id="pnlMfa" runat="server" visible="false" cssclass="dnnMfa" defaultbutton="cmdMfaVerify">
        <h2><asp:label id="lblMfaTitle" runat="server" resourcekey="MfaTitle" /></h2>
        <asp:placeholder id="phMfaSetup" runat="server">
            <div class="dnnFormMessage dnnFormInfo"><asp:label id="lblMfaSetupHelp" runat="server" resourcekey="MfaSetupHelp" /></div>
            <asp:panel id="pnlMfaQrCode" runat="server" cssclass="dnnMfaQrCode" />
            <div class="dnnFormItem">
                <dnn:label id="plMfaKey" controlname="lblMfaKey" runat="server" resourcekey="MfaKey" />
                <asp:label id="lblMfaKey" runat="server" cssclass="dnnMfaCode" enableviewstate="false" />
            </div>
        </asp:placeholder>
        <asp:placeholder id="phMfaCode" runat="server">
            <div class="dnnFormItem">
                <dnn:label id="plMfaCode" controlname="txtMfaCode" runat="server" resourcekey="MfaCode" />
                <asp:textbox id="txtMfaCode" runat="server" maxlength="30" autocomplete="one-time-code" />
            </div>
            <ul class="dnnActions dnnClear">
                <li><asp:LinkButton id="cmdMfaVerify" runat="server" resourcekey="cmdMfaVerify" cssclass="dnnPrimaryAction" causesvalidation="false" /></li>
            </ul>
        </asp:placeholder>
        <asp:placeholder id="phMfaRecovery" runat="server">
            <div class="dnnFormMessage dnnFormWarning"><asp:label id="lblMfaRecoveryHelp" runat="server" resourcekey="MfaRecoveryHelp" /></div>
            <p class="dnnMfaCode"><asp:label id="lblMfaRecoveryCode" runat="server" /></p>
            <ul class="dnnActions dnnClear">
                <li><asp:LinkButton id="cmdMfaContinue" runat="server" resourcekey="cmdMfaContinue" cssclass="dnnPrimaryAction" causesvalidation="false" /></li>
            </ul>
        </asp:placeholder>
    </asp:panel>
</div>
