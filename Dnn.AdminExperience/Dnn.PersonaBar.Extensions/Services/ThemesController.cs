// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Themes.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Web.Http;
    using System.Xml;

    using Dnn.PersonaBar.Library;
    using Dnn.PersonaBar.Library.Attributes;
    using Dnn.PersonaBar.Themes.Components;
    using Dnn.PersonaBar.Themes.Components.DTO;

    using DotNetNuke.Abstractions.Application;
    using DotNetNuke.Common;
    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Entities.Modules;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Instrumentation;
    using DotNetNuke.Services.Localization;
    using DotNetNuke.UI.Skins;
    using DotNetNuke.Web.Api;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// Provides Persona Bar API endpoints to view, apply, restore, parse, update, and remove portal themes and theme
    /// assets.
    /// </summary>
    /// <remarks>Supports portal and host theme operations, including editable skin token metadata and current
    /// theme resolution for site and admin contexts.</remarks>
    [MenuPermission(MenuName = Components.Constants.MenuName)]
    public class ThemesController : PersonaBarApiController
    {
        private static readonly ILogger Logger = DnnLoggingController.GetLogger<ThemesController>();
        private readonly IThemesController controller;
        private readonly IHostSettings hostSettings;
        private readonly IApplicationStatusInfo appStatus;
        private readonly ILocaleController localeController;
        private readonly IPortalController portalController;

        /// <summary>Initializes a new instance of the <see cref="ThemesController"/> class.</summary>
        public ThemesController()
            : this(null, null, null, null, null)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="ThemesController"/> class.</summary>
        /// <param name="controller">The themes controller.</param>
        /// <param name="hostSettings">The host settings.</param>
        /// <param name="appStatus">The application status.</param>
        /// <param name="localeController">The locale controller.</param>
        /// <param name="portalController">The portal controller.</param>
        public ThemesController(
            IThemesController controller,
            IHostSettings hostSettings,
            IApplicationStatusInfo appStatus,
            ILocaleController localeController,
            IPortalController portalController)
        {
            this.controller = controller ?? Globals.GetCurrentServiceProvider().GetRequiredService<IThemesController>();
            this.hostSettings = hostSettings ?? Globals.GetCurrentServiceProvider().GetRequiredService<IHostSettings>();
            this.appStatus = appStatus ?? Globals.GetCurrentServiceProvider().GetRequiredService<IApplicationStatusInfo>();
            this.localeController = localeController ?? Globals.GetCurrentServiceProvider().GetRequiredService<ILocaleController>();
            this.portalController = portalController ?? Globals.GetCurrentServiceProvider().GetRequiredService<IPortalController>();
        }

        /// <summary>
        /// Gets the current theme.
        /// </summary>
        /// <remarks>The language parameter is currently not used when building the response.</remarks>
        /// <param name="language">The language code for the requested theme.</param>
        /// <returns>An <see cref="HttpResponseMessage"/> containing the current theme with status code 200 (OK), or an error
        /// response with status code 500 (Internal Server Error) if an exception occurs.</returns>
        [HttpGet]
        public HttpResponseMessage GetCurrentTheme(string language)
        {
            try
            {
                return this.Request.CreateResponse(HttpStatusCode.OK, this.GetCurrentThemeObject());
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetCurrentThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Gets the available layouts and containers for the current portal at the specified theme level.
        /// </summary>
        /// <param name="level">Theme level used to select which layouts and containers to include.</param>
        /// <returns>An HTTP response containing the layouts and containers when successful; otherwise an internal server error
        /// response with the error message.</returns>
        [HttpGet]
        public HttpResponseMessage GetThemes(ThemeLevel level)
        {
            try
            {
                return this.Request.CreateResponse(HttpStatusCode.OK, new
                {
                    Layouts = this.controller.GetLayouts(this.PortalSettings, level),
                    Containers = this.controller.GetContainers(this.PortalSettings, level),
                });
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetThemesException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Gets the files for a theme package matching the specified theme name, theme type, and theme level.
        /// </summary>
        /// <remarks>Returns 200 (OK) with theme files, 404 (Not Found) when no matching theme exists, and
        /// 500 (Internal Server Error) when an exception occurs.</remarks>
        /// <param name="themeName">The package name of the theme to locate.</param>
        /// <param name="type">The theme category to search, such as skin or container.</param>
        /// <param name="level">The scope level at which to search for the theme.</param>
        /// <returns>An HTTP response containing the theme files when found; otherwise an error response indicating not found or
        /// internal server error.</returns>
        [HttpGet]
        public HttpResponseMessage GetThemeFiles(string themeName, ThemeType type, ThemeLevel level)
        {
            try
            {
                var theme = (type == ThemeType.Skin ? this.controller.GetLayouts(this.PortalSettings, level)
                                                    : this.controller.GetContainers(this.PortalSettings, level))
                            .FirstOrDefault(t => t.PackageName.Equals(themeName, StringComparison.OrdinalIgnoreCase));

                if (theme == null)
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.NotFound, "ThemeNotFound");
                }

                return this.Request.CreateResponse(HttpStatusCode.OK, this.controller.GetThemeFiles(this.PortalSettings, theme));
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetThemeFilesException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Applies the selected theme to the portal and returns the current theme information.
        /// </summary>
        /// <remarks>Logs any exception and returns an internal server error response.</remarks>
        /// <param name="applyTheme">Contains the theme file and scope to apply.</param>
        /// <param name="language">Specifies the language context for the request.</param>
        /// <returns>An HTTP response containing the current theme on success, or an error response when the operation fails.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdvancedPermission(MenuName = Components.Constants.MenuName, Permission = Components.Constants.Edit)]
        public HttpResponseMessage ApplyTheme(ApplyThemeInfo applyTheme, string language)
        {
            try
            {
                this.controller.ApplyTheme(this.PortalId, applyTheme.ThemeFile, applyTheme.Scope);
                return this.Request.CreateResponse(HttpStatusCode.OK, this.GetCurrentThemeObject());
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerApplyThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Applies the selected theme as the default theme for the specified level.
        /// </summary>
        /// <param name="defaultTheme">Contains the theme name and theme level to apply.</param>
        /// <param name="language">Specifies the culture identifier for the request.</param>
        /// <returns>An HTTP response containing the updated current theme when successful; otherwise an error response
        /// indicating that the theme was not found, has no theme files, or the operation failed.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdvancedPermission(MenuName = Components.Constants.MenuName, Permission = Components.Constants.Edit)]
        public HttpResponseMessage ApplyDefaultTheme(ApplyDefaultThemeInfo defaultTheme, string language)
        {
            try
            {
                var themeInfo = this.controller.GetLayouts(this.PortalSettings, ThemeLevel.All)
                                    .FirstOrDefault(
                                        t => t.PackageName.Equals(defaultTheme.ThemeName, StringComparison.OrdinalIgnoreCase)
                                                && t.Level == defaultTheme.Level);

                if (themeInfo == null)
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.NotFound, "ThemeNotFound");
                }

                var themeFiles = this.controller.GetThemeFiles(this.PortalSettings, themeInfo);
                if (themeFiles.Count == 0)
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.NotFound, "NoThemeFile");
                }

                this.controller.ApplyDefaultTheme(this.PortalSettings, defaultTheme.ThemeName, defaultTheme.Level);
                return this.Request.CreateResponse(HttpStatusCode.OK, this.GetCurrentThemeObject());
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerApplyDefaultThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Deletes a theme package for the current portal after validating access rules.
        /// </summary>
        /// <remarks>Global theme deletion requires superuser privileges.</remarks>
        /// <param name="theme">The theme package to delete, including its scope and identifying information.</param>
        /// <returns>An <see cref="HttpResponseMessage"/> with HTTP 200 (OK) when deletion succeeds, HTTP 400 (BadRequest) when
        /// deleting a global theme without superuser privileges, or HTTP 500 (InternalServerError) when an error
        /// occurs.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdvancedPermission(MenuName = Components.Constants.MenuName, Permission = Components.Constants.Edit)]
        public HttpResponseMessage DeleteThemePackage(ThemeInfo theme)
        {
            try
            {
                if (theme.Level == ThemeLevel.Global && !this.UserInfo.IsSuperUser)
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "NoPermission");
                }

                this.controller.DeleteThemePackage(this.PortalSettings, theme);
                return this.Request.CreateResponse(HttpStatusCode.OK, new { });
            }
            catch (InvalidOperationException ex)
            {
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerDeleteThemePackageException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Gets editable skin control tokens mapped to their control source paths.
        /// </summary>
        /// <remarks>Only skin controls with non-empty <c>ControlKey</c> and <c>ControlSrc</c> are
        /// included. Access is restricted to host users.</remarks>
        /// <returns>An <see cref="HttpResponseMessage"/> with status 200 (OK) and a collection of <see cref="ListItemInfo"/>
        /// entries containing token keys as text and control source paths as values; otherwise status 500
        /// (InternalServerError) with an error response.</returns>
        [HttpGet]
        [RequireHost]
        public HttpResponseMessage GetEditableTokens()
        {
            try
            {
                var tokens = SkinControlController.GetSkinControls().Values
                    .Where(c => !string.IsNullOrEmpty(c.ControlKey) && !string.IsNullOrEmpty(c.ControlSrc))
                    .Select(c => new ListItemInfo { Text = c.ControlKey, Value = c.ControlSrc });

                return this.Request.CreateResponse(HttpStatusCode.OK, tokens);
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetEditableTokensException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Gets the editable setting names for a valid skin control token.
        /// </summary>
        /// <remarks>Accessible only to host users.</remarks>
        /// <param name="token">Skin control source token used to validate the request and locate the corresponding settings file.</param>
        /// <returns>An HTTP response containing 200 (OK) with a list of editable setting names when successful, 400 (Bad
        /// Request) when the token is invalid, or 500 (Internal Server Error) when processing fails.</returns>
        [HttpGet]
        [RequireHost]
        public HttpResponseMessage GetEditableSettings(string token)
        {
            try
            {
                if (!SkinControlController.GetSkinControls().Values.Select(sc => sc.ControlSrc).ToHashSet(StringComparer.OrdinalIgnoreCase).Contains(token))
                {
                    return this.Request.CreateResponse(HttpStatusCode.BadRequest);
                }

                var strFile = this.appStatus.ApplicationMapPath + @"\" + token.ToLowerInvariant().Replace("/", @"\").Replace(".ascx", ".xml");
                var settings = new List<ListItemInfo>();
                if (File.Exists(strFile))
                {
                    var xmlDoc = new XmlDocument { XmlResolver = null };
                    using (var xmlReader = XmlReader.Create(strFile, new XmlReaderSettings { XmlResolver = null, }))
                    {
                        xmlDoc.Load(xmlReader);
                    }

                    foreach (XmlNode xmlSetting in xmlDoc.SelectNodes("//Settings/Setting"))
                    {
                        settings.Add(new ListItemInfo(xmlSetting.SelectSingleNode("Name").InnerText, xmlSetting.SelectSingleNode("Name").InnerText));
                    }
                }

                return this.Request.CreateResponse(HttpStatusCode.OK, settings);
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetEditableSettingsException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Gets the editable value for a skin control setting from the control’s XML definition.
        /// </summary>
        /// <remarks>Requires host authorization. Returns 400 when the token is not a registered skin
        /// control source, 200 with an object containing `Value` when processed, and 500 when an unexpected error
        /// occurs.</remarks>
        /// <param name="token">Skin control source path used to validate the control and resolve the XML settings file.</param>
        /// <param name="setting">Name of the setting to look up in the XML settings.</param>
        /// <returns>An HTTP response containing the resolved value payload on success, or an error status when the token is
        /// invalid or an exception occurs.</returns>
        [HttpGet]
        [RequireHost]
        public HttpResponseMessage GetEditableValues(string token, string setting)
        {
            try
            {
                if (!SkinControlController.GetSkinControls().Values.Select(sc => sc.ControlSrc).ToHashSet(StringComparer.OrdinalIgnoreCase).Contains(token))
                {
                    return this.Request.CreateResponse(HttpStatusCode.BadRequest);
                }

                var strFile = this.appStatus.ApplicationMapPath + @"\" + token.ToLowerInvariant().Replace("/", @"\").Replace(".ascx", ".xml");
                var value = string.Empty;
                if (File.Exists(strFile))
                {
                    var xmlDoc = new XmlDocument { XmlResolver = null };
                    using (var xmlReader = XmlReader.Create(strFile, new XmlReaderSettings { XmlResolver = null, }))
                    {
                        xmlDoc.Load(xmlReader);
                    }

                    foreach (XmlNode xmlSetting in xmlDoc.SelectNodes("//Settings/Setting"))
                    {
                        if (xmlSetting.SelectSingleNode("Name").InnerText == setting)
                        {
                            string strValue = xmlSetting.SelectSingleNode("Value").InnerText;
                            switch (strValue)
                            {
                                case "":
                                    break;
                                case "[TABID]":
                                    value = "Pages";
                                    break;
                                default:
                                    value = strValue;
                                    break;
                            }
                        }
                    }
                }

                return this.Request.CreateResponse(HttpStatusCode.OK, new { Value = value });
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerGetEditableValuesException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Updates a theme token mapping for the current portal after validating the requested token and theme path
        /// permissions.
        /// </summary>
        /// <remarks>Accepts only host-authorized requests with a valid anti-forgery token. Returns
        /// BadRequest for invalid token values or insufficient path permissions, and InternalServerError when an
        /// unexpected error occurs.</remarks>
        /// <param name="updateTheme">Theme update details, including the token identifier and theme path.</param>
        /// <returns>An <see cref="HttpResponseMessage"/> indicating success when the theme is updated, or an error response when
        /// validation fails or an exception occurs.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireHost]
        public HttpResponseMessage UpdateTheme(UpdateThemeInfo updateTheme)
        {
            try
            {
                var token = SkinControlController.GetSkinControls().Values.FirstOrDefault(t => t.ControlSrc == updateTheme.Token);
                if (token == null)
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "InvalidParameter");
                }

                if (!Components.ThemesController.IsValidThemeSettingName(updateTheme.Setting)
                    || !Components.ThemesController.IsValidThemeSettingValue(updateTheme.Value))
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "InvalidParameter");
                }

                var themeFilePath = updateTheme.Path ?? string.Empty;
                if ((!themeFilePath.StartsWith("[g]", StringComparison.OrdinalIgnoreCase) && !themeFilePath.StartsWith("[l]", StringComparison.OrdinalIgnoreCase) && !themeFilePath.StartsWith("[s]", StringComparison.OrdinalIgnoreCase))
                    || (themeFilePath.StartsWith("[g]", StringComparison.OrdinalIgnoreCase) && !this.UserInfo.IsSuperUser))
                {
                    return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "InvalidPermission");
                }

                updateTheme.Token = token.ControlKey;
                this.controller.UpdateTheme(this.PortalSettings, updateTheme);
                return this.Request.CreateResponse(HttpStatusCode.OK, new { });
            }
            catch (ArgumentException ex)
            {
                Logger.ThemesControllerUpdateThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "InvalidParameter");
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerUpdateThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Parses the layout and container theme components that match the specified theme name and level.
        /// </summary>
        /// <param name="parseTheme">Contains the theme name, theme level, and parse type used to locate and parse matching theme components.</param>
        /// <returns>An HTTP response indicating the result of the parse operation: 200 (OK) when processing completes, or 500
        /// (InternalServerError) when an error occurs.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequireHost]
        public HttpResponseMessage ParseTheme(ParseThemeInfo parseTheme)
        {
            try
            {
                var themeName = parseTheme.ThemeName;

                var layout = this.controller.GetLayouts(this.PortalSettings, ThemeLevel.All)
                                .FirstOrDefault(t => t.PackageName.Equals(themeName, StringComparison.OrdinalIgnoreCase) && t.Level == parseTheme.Level);

                if (layout != null)
                {
                    this.controller.ParseTheme(this.PortalSettings, layout, parseTheme.ParseType);
                }

                var container = this.controller.GetContainers(this.PortalSettings, ThemeLevel.All)
                                .FirstOrDefault(t => t.PackageName.Equals(themeName, StringComparison.OrdinalIgnoreCase) && t.Level == parseTheme.Level);

                if (container != null)
                {
                    this.controller.ParseTheme(this.PortalSettings, container, parseTheme.ParseType);
                }

                return this.Request.CreateResponse(HttpStatusCode.OK, new { });
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerParseThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        /// <summary>
        /// Restores the portal and admin skin and container settings to their default root values and clears the portal
        /// cache.
        /// </summary>
        /// <param name="language">The language code for the request context.</param>
        /// <returns>An <see cref="HttpResponseMessage"/> containing the current theme information with HTTP 200 on success, or
        /// an error response with HTTP 500 if restoration fails.</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdvancedPermission(MenuName = Components.Constants.MenuName, Permission = Components.Constants.Edit)]
        public HttpResponseMessage RestoreTheme(string language)
        {
            try
            {
                SkinController.SetSkin(SkinController.RootSkin, this.PortalId, SkinType.Portal, string.Empty);
                SkinController.SetSkin(SkinController.RootContainer, this.PortalId, SkinType.Portal, string.Empty);
                SkinController.SetSkin(SkinController.RootSkin, this.PortalId, SkinType.Admin, string.Empty);
                SkinController.SetSkin(SkinController.RootContainer, this.PortalId, SkinType.Admin, string.Empty);
                DataCache.ClearPortalCache(this.PortalId, true);

                return this.Request.CreateResponse(HttpStatusCode.OK, this.GetCurrentThemeObject());
            }
            catch (Exception ex)
            {
                Logger.ThemesControllerRestoreThemeException(ex);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, ex.Message);
            }
        }

        private object GetCurrentThemeObject()
        {
            var cultureCode = this.localeController.GetCurrentLocale(this.PortalId).Code;
            var siteLayout = PortalController.GetPortalSetting(this.portalController, "DefaultPortalSkin", this.PortalId, this.hostSettings.DefaultPortalSkin, cultureCode);
            var siteContainer = PortalController.GetPortalSetting(this.portalController, "DefaultPortalContainer", this.PortalId, this.hostSettings.DefaultPortalContainer, cultureCode);
            var editLayout = PortalController.GetPortalSetting(this.portalController, "DefaultAdminSkin", this.PortalId, this.hostSettings.DefaultAdminSkin, cultureCode);
            var editContainer = PortalController.GetPortalSetting(this.portalController, "DefaultAdminContainer", this.PortalId, this.hostSettings.DefaultAdminContainer, cultureCode);

            return new
            {
                SiteLayout = this.controller.GetThemeFile(this.PortalSettings, siteLayout, ThemeType.Skin),
                SiteContainer = this.controller.GetThemeFile(this.PortalSettings, siteContainer, ThemeType.Container),
                EditLayout = this.controller.GetThemeFile(this.PortalSettings, editLayout, ThemeType.Skin),
                EditContainer = this.controller.GetThemeFile(this.PortalSettings, editContainer, ThemeType.Container),
            };
        }
    }
}
