// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information
namespace DotNetNuke.Entities.Urls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Globalization;
    using System.Text.RegularExpressions;
    using System.Web;

    using DotNetNuke.Abstractions.Portals;
    using DotNetNuke.Common;
    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Tabs;

    /// <summary>
    /// Basic Friendly URL Provider.
    /// </summary>
    internal class BasicFriendlyUrlProvider : FriendlyUrlProviderBase
    {
        private const string RegexMatchExpression = "[^a-zA-Z0-9 ]";
        private static readonly Regex FriendlyPathRx = new Regex("(.[^\\\\?]*)\\\\?(.*)", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex DefaultPageRx = new Regex(Globals.glbDefaultPage, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private readonly string fileExtension;
        private readonly bool includePageName;
        private readonly string regexMatch;

        /// <summary>Initializes a new instance of the <see cref="BasicFriendlyUrlProvider"/> class.</summary>
        /// <param name="attributes">The provider attributes.</param>
        internal BasicFriendlyUrlProvider(NameValueCollection attributes)
            : base(attributes)
        {
            // Read the attributes for this provider
            this.includePageName = string.IsNullOrEmpty(attributes["includePageName"]) || bool.Parse(attributes["includePageName"]);
            this.regexMatch = !string.IsNullOrEmpty(attributes["regexMatch"]) ? attributes["regexMatch"] : RegexMatchExpression;
            this.fileExtension = !string.IsNullOrEmpty(attributes["fileExtension"]) ? attributes["fileExtension"] : ".aspx";
        }

        /// <summary>
        /// Gets the file extension.
        /// </summary>
        public string FileExtension
        {
            get { return this.fileExtension; }
        }

        /// <summary>
        /// Gets a value indicating whether to include the page name.
        /// </summary>
        public bool IncludePageName
        {
            get { return this.includePageName; }
        }

        /// <summary>
        /// Gets the regex match.
        /// </summary>
        public string RegexMatch
        {
            get { return this.regexMatch; }
        }

        /// <inheritdoc />
        internal override string FriendlyUrl(TabInfo tab, string path)
        {
            return this.FriendlyUrl(tab, path, Globals.glbDefaultPage, PortalSettings.Current);
        }

        /// <inheritdoc />
        internal override string FriendlyUrl(TabInfo tab, string path, string pageName)
        {
            return this.FriendlyUrl(tab, path, pageName, PortalSettings.Current);
        }

        /// <inheritdoc />
        internal override string FriendlyUrl(TabInfo tab, string path, string pageName, IPortalSettings settings)
        {
            IPortalAliasInfo portalAliasInfo = ((PortalSettings)settings)?.PortalAlias;
            return this.FriendlyUrl(tab, path, pageName, portalAliasInfo?.HttpAlias, settings);
        }

        /// <inheritdoc />
        internal override string FriendlyUrl(TabInfo tab, string path, string pageName, string portalAlias)
        {
            return this.FriendlyUrl(tab, path, pageName, portalAlias, null);
        }

        /// <summary>AddPage adds the page to the friendly url.</summary>
        /// <param name="path">The path to format.</param>
        /// <param name="pageName">The page name.</param>
        /// <returns>The formatted url.</returns>
        private static string AddPage(string path, string pageName)
        {
            string friendlyPath = path;
            if (friendlyPath.EndsWith("/", StringComparison.Ordinal))
            {
                friendlyPath = $"{friendlyPath}{pageName}";
            }
            else
            {
                friendlyPath = $"{friendlyPath}/{pageName}";
            }

            return friendlyPath;
        }

        private static string BuildNormalizedQueryPair(string key, string value)
        {
            var decodedKey = HttpUtility.UrlDecode(key) ?? string.Empty;
            var decodedValue = HttpUtility.UrlDecode(value) ?? string.Empty;
            return HttpUtility.UrlEncode(decodedKey) + "=" + HttpUtility.UrlEncode(decodedValue);
        }

        private static string CheckPathLength(string friendlyPath, string originalpath)
        {
            if (friendlyPath.Length >= 260)
            {
                return Globals.ResolveUrl(originalpath);
            }

            return friendlyPath;
        }

        /// <summary>GetFriendlyAlias gets the Alias root of the friendly url.</summary>
        /// <param name="path">The path to format.</param>
        /// <param name="portalAlias">The portal alias of the site.</param>
        /// <param name="isPagePath">Whether is a relative page path.</param>
        /// <returns>The formatted url.</returns>
        private static string GetFriendlyAlias(string path, string portalAlias, bool isPagePath)
        {
            string friendlyPath = path;
            string matchString = string.Empty;
            if (!string.IsNullOrEmpty(portalAlias))
            {
                string httpAlias = Globals.AddHTTP(portalAlias).ToLowerInvariant();
                if (HttpContext.Current?.Items["UrlRewrite:OriginalUrl"] != null)
                {
                    string originalUrl =
                        HttpContext.Current.Items["UrlRewrite:OriginalUrl"].ToString().ToLowerInvariant();
                    httpAlias = Globals.AddPort(httpAlias, originalUrl);
                    if (originalUrl.StartsWith(httpAlias, StringComparison.OrdinalIgnoreCase))
                    {
                        matchString = httpAlias;
                    }

                    if (string.IsNullOrEmpty(matchString))
                    {
                        // Manage the special case where original url contains the alias as
                        // http://www.domain.com/Default.aspx?alias=www.domain.com/child"
                        Match portalMatch = Regex.Match(originalUrl, "^?alias=" + portalAlias, RegexOptions.IgnoreCase);
                        if (!ReferenceEquals(portalMatch, Match.Empty))
                        {
                            matchString = httpAlias;
                        }
                    }

                    if (string.IsNullOrEmpty(matchString))
                    {
                        // Manage the special case of child portals
                        // http://www.domain.com/child/default.aspx
                        string tempurl = HttpContext.Current.Request.Url.Host + Globals.ResolveUrl(friendlyPath);
                        if (!tempurl.Contains(portalAlias))
                        {
                            matchString = httpAlias;
                        }
                    }

                    if (string.IsNullOrEmpty(matchString))
                    {
                        // manage the case where the current hostname is www.domain.com and the portalalias is domain.com
                        // (this occurs when www.domain.com is not listed as portal alias for the portal, but domain.com is)
                        string wwwHttpAlias = Globals.AddHTTP("www." + portalAlias);
                        if (originalUrl.StartsWith(wwwHttpAlias, StringComparison.OrdinalIgnoreCase))
                        {
                            matchString = wwwHttpAlias;
                        }
                    }
                }
                else
                {
                    matchString = httpAlias;
                }
            }

            if (!string.IsNullOrEmpty(matchString))
            {
                if (path.Contains("~", StringComparison.Ordinal))
                {
                    friendlyPath = friendlyPath.Replace(matchString.EndsWith("/", StringComparison.Ordinal) ? "~/" : "~", matchString);
                }
                else
                {
                    friendlyPath = matchString + friendlyPath;
                }
            }
            else
            {
                friendlyPath = Globals.ResolveUrl(friendlyPath);
            }

            if (friendlyPath.StartsWith("//", StringComparison.Ordinal) && isPagePath)
            {
                friendlyPath = friendlyPath.Substring(1);
            }

            return friendlyPath;
        }

        private static Dictionary<string, string> GetQueryStringDictionary(string path)
        {
            string[] parts = path.Split('?');
            var results = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (parts.Length == 2)
            {
                foreach (string part in parts[1].Split('&'))
                {
                    string[] keyvalue = part.Split('=');
                    if (keyvalue.Length == 2)
                    {
                        results[keyvalue[0]] = keyvalue[1];
                    }
                }
            }

            return results;
        }

        /// <summary>GetFriendlyQueryString gets the Querystring part of the friendly url.</summary>
        /// <param name="tab">The tab whose url is being formatted.</param>
        /// <param name="path">The path to format.</param>
        /// <param name="pageName">The Page name.</param>
        /// <returns>The formatted url.</returns>
        private string GetFriendlyQueryString(TabInfo tab, string path, string pageName)
        {
            string friendlyPath = path;
            Match queryStringMatch = FriendlyPathRx.Match(friendlyPath);
            string queryStringSpecialChars = string.Empty;
            if (!ReferenceEquals(queryStringMatch, Match.Empty))
            {
                friendlyPath = queryStringMatch.Groups[1].Value;
                friendlyPath = DefaultPageRx.Replace(friendlyPath, string.Empty);
                string queryString = queryStringMatch.Groups[2].Value.Replace("&amp;", "&");
                if (queryString.StartsWith("?", StringComparison.Ordinal))
                {
                    queryString = queryString.TrimStart(Convert.ToChar("?"));
                }

                string[] nameValuePairs = queryString.Split(Convert.ToChar("&"));
                for (int i = 0; i <= nameValuePairs.Length - 1; i++)
                {
                    string pathToAppend = string.Empty;
                    string[] pair = nameValuePairs[i].Split(Convert.ToChar("="));

                    // Add name part of name/value pair
                    if (friendlyPath.EndsWith("/", StringComparison.Ordinal))
                    {
                        pathToAppend = pathToAppend + pair[0];
                    }
                    else
                    {
                        pathToAppend = pathToAppend + "/" + pair[0];
                    }

                    if (pair.Length > 1)
                    {
                        if (!string.IsNullOrEmpty(pair[1]))
                        {
                            if (!Regex.IsMatch(pair[1], this.regexMatch))
                            {
                                // Contains Non-AlphaNumeric Characters
                                if (pair[0].Equals("tabid", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (Globals.NumberMatchRegex.IsMatch(pair[1]))
                                    {
                                        if (tab != null)
                                        {
                                            var tabId = Convert.ToInt32(pair[1], CultureInfo.InvariantCulture);
                                            if (tab.TabID == tabId)
                                            {
                                                if (!string.IsNullOrEmpty(tab.TabPath) && this.IncludePageName)
                                                {
                                                    pathToAppend = tab.TabPath.Replace("//", "/").TrimStart('/') + "/" + pathToAppend;
                                                }
                                            }
                                        }
                                    }
                                }

                                pathToAppend = pathToAppend + "/" + HttpUtility.UrlPathEncode(pair[1]);
                            }
                            else
                            {
                                // Rewrite into URL, contains only alphanumeric and the % or space
                                var queryPair = BuildNormalizedQueryPair(pair[0], pair[1]);
                                if (string.IsNullOrEmpty(queryStringSpecialChars))
                                {
                                    queryStringSpecialChars = queryPair;
                                }
                                else
                                {
                                    queryStringSpecialChars = queryStringSpecialChars + "&" + queryPair;
                                }

                                pathToAppend = string.Empty;
                            }
                        }
                        else
                        {
                            pathToAppend = pathToAppend + "/" + HttpUtility.UrlPathEncode(' '.ToString());
                        }
                    }

                    friendlyPath = friendlyPath + pathToAppend;
                }
            }

            if (!string.IsNullOrEmpty(queryStringSpecialChars))
            {
                return AddPage(friendlyPath, pageName) + "?" + queryStringSpecialChars;
            }

            return AddPage(friendlyPath, pageName);
        }

        private string FriendlyUrl(TabInfo tab, string path, string pageName, string portalAlias, IPortalSettings portalSettings)
        {
            string friendlyPath = path;
            bool isPagePath = tab != null;

            if (this.UrlFormat == UrlFormatType.HumanFriendly)
            {
                if (tab != null)
                {
                    Dictionary<string, string> queryStringDic = GetQueryStringDictionary(path);
                    if (queryStringDic.Count == 0 || (queryStringDic.Count == 1 && queryStringDic.ContainsKey("tabid")))
                    {
                        friendlyPath = GetFriendlyAlias("~/" + tab.TabPath.Replace("//", "/").TrimStart('/') + ".aspx", portalAlias, true);
                    }
                    else if (queryStringDic.Count == 2 && queryStringDic.ContainsKey("tabid") && queryStringDic.ContainsKey("language"))
                    {
                        if (!tab.IsNeutralCulture)
                        {
                            friendlyPath = GetFriendlyAlias(
                                "~/" + tab.CultureCode + "/" + tab.TabPath.Replace("//", "/").TrimStart('/') + ".aspx",
                                portalAlias,
                                true)
                                                .ToLowerInvariant();
                        }
                        else
                        {
                            friendlyPath = GetFriendlyAlias(
                                "~/" + queryStringDic["language"] + "/" + tab.TabPath.Replace("//", "/").TrimStart('/') + ".aspx",
                                portalAlias,
                                true)
                                            .ToLowerInvariant();
                        }
                    }
                    else
                    {
                        if (queryStringDic.TryGetValue("ctl", out var controlKey) && !queryStringDic.ContainsKey("language"))
                        {
                            switch (controlKey.ToLowerInvariant())
                            {
                                case "terms":
                                    friendlyPath = GetFriendlyAlias("~/terms.aspx", portalAlias, true);
                                    break;
                                case "privacy":
                                    friendlyPath = GetFriendlyAlias("~/privacy.aspx", portalAlias, true);
                                    break;
                                case "login":
                                    friendlyPath = queryStringDic.TryGetValue("returnurl", out var loginReturnUrl)
                                                    ? GetFriendlyAlias("~/login.aspx?ReturnUrl=" + loginReturnUrl, portalAlias, true)
                                                    : GetFriendlyAlias("~/login.aspx", portalAlias, true);
                                    break;
                                case "register":
                                    friendlyPath = queryStringDic.TryGetValue("returnurl", out var registerReturnUrl)
                                                    ? GetFriendlyAlias("~/register.aspx?returnurl=" + registerReturnUrl, portalAlias, true)
                                                    : GetFriendlyAlias("~/register.aspx", portalAlias, true);
                                    break;
                                default:
                                    // Return Search engine friendly version
                                    return this.GetFriendlyQueryString(tab, GetFriendlyAlias(path, portalAlias, true), pageName);
                            }
                        }
                        else
                        {
                            // Return Search engine friendly version
                            return this.GetFriendlyQueryString(tab, GetFriendlyAlias(path, portalAlias, true), pageName);
                        }
                    }
                }
            }
            else
            {
                // Return Search engine friendly version
                friendlyPath = this.GetFriendlyQueryString(tab, GetFriendlyAlias(path, portalAlias, isPagePath), pageName);
            }

            friendlyPath = CheckPathLength(Globals.ResolveUrl(friendlyPath), path);

            // Replace http:// by https:// if SSL is enabled and site is marked as secure
            // (i.e. requests to http://... will be redirected to https://...)
            portalSettings ??= PortalController.Instance.GetCurrentSettings();
            if (tab != null
                && portalSettings is { SSLEnabled: true, }
                && (tab.IsSecure || portalSettings.SSLSetup == Abstractions.Security.SiteSslSetup.On)
                && friendlyPath.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase))
            {
                friendlyPath = "https://" + friendlyPath.Substring("http://".Length);

                // If portal's "SSL URL" setting is defined: Use "SSL URL" instead of current portal alias
                var sslUrl = portalSettings.SSLURL;
                if (!string.IsNullOrEmpty(sslUrl))
                {
                    friendlyPath = friendlyPath.Replace("https://" + portalAlias, "https://" + sslUrl);
                }
            }

            return friendlyPath;
        }
    }
}
