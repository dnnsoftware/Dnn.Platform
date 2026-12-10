// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Entities.Tabs
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Security;
    using Newtonsoft.Json;

    public class PageHeaderTagInfo
    {
        public const string SettingPrefix = "PageHeaderTag_";

        /// <summary>The setting that stores tag names in render order.</summary>
        public const string OrderSettingName = "PageHeaderTagOrder";

        public string Name { get; set; }

        public string Content { get; set; }

        public string SettingName => SettingPrefix + this.Name;

        public static IList<PageHeaderTagInfo> FromSettings(IDictionary settings)
        {
            var items = new List<PageHeaderTagInfo>();
            if (settings == null)
            {
                return items;
            }

            foreach (DictionaryEntry entry in settings)
            {
                var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(key) || !key.StartsWith(SettingPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var name = key.Substring(SettingPrefix.Length);
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                items.Add(new PageHeaderTagInfo
                {
                    Name = name,
                    Content = Convert.ToString(entry.Value, CultureInfo.InvariantCulture),
                });
            }

            var positions = ReadOrder(settings[OrderSettingName] as string);
            return items.OrderBy(item => positions.TryGetValue(item.Name, out var index) ? index : int.MaxValue)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static IList<PageHeaderTagInfo> GetTabItems(int tabId)
        {
            return FromSettings(TabController.Instance.GetTabSettings(tabId));
        }

        public static IList<PageHeaderTagInfo> GetPortalItems(int portalId, string cultureCode = null)
        {
            var settings = string.IsNullOrEmpty(cultureCode)
                ? PortalController.Instance.GetPortalSettings(portalId)
                : PortalController.Instance.GetPortalSettings(portalId, cultureCode);

            return FromSettings(new Hashtable(settings));
        }

        public static string Render(IEnumerable<PageHeaderTagInfo> items)
        {
            if (items == null)
            {
                return string.Empty;
            }

            return string.Join(Environment.NewLine, items.Select(item => item.Content).Where(content => !string.IsNullOrWhiteSpace(content)));
        }

        public static void SaveTabItems(int tabId, IEnumerable<PageHeaderTagInfo> items)
        {
            var normalizedItems = Normalize(items);
            var targetSettingNames = new HashSet<string>(normalizedItems.Select(item => item.SettingName), StringComparer.OrdinalIgnoreCase);
            var existingSettingNames = TabController.Instance.GetTabSettings(tabId)
                .Cast<DictionaryEntry>()
                .Select(entry => Convert.ToString(entry.Key, CultureInfo.InvariantCulture))
                .Where(key => !string.IsNullOrEmpty(key))
                .ToList();

            foreach (var key in existingSettingNames)
            {
                if (key.StartsWith(SettingPrefix, StringComparison.Ordinal) && !targetSettingNames.Contains(key))
                {
                    TabController.Instance.DeleteTabSetting(tabId, key);
                }
            }

            foreach (var item in normalizedItems)
            {
                TabController.Instance.UpdateTabSetting(tabId, item.SettingName, item.Content);
            }

            if (normalizedItems.Count > 0 || existingSettingNames.Contains(OrderSettingName))
            {
                TabController.Instance.UpdateTabSetting(tabId, OrderSettingName, SerializeOrder(normalizedItems));
            }
        }

        public static void SavePortalItems(int portalId, IEnumerable<PageHeaderTagInfo> items, string cultureCode = null)
        {
            var normalizedItems = Normalize(items);
            var targetSettingNames = new HashSet<string>(normalizedItems.Select(item => item.SettingName), StringComparer.OrdinalIgnoreCase);
            var existingSettingNames = (string.IsNullOrEmpty(cultureCode)
                ? PortalController.Instance.GetPortalSettings(portalId)
                : PortalController.Instance.GetPortalSettings(portalId, cultureCode))
                .Keys
                .Where(key => !string.IsNullOrEmpty(key))
                .ToList();

            foreach (var key in existingSettingNames)
            {
                if (key.StartsWith(SettingPrefix, StringComparison.Ordinal) && !targetSettingNames.Contains(key))
                {
                    PortalController.DeletePortalSetting(portalId, key, cultureCode ?? Null.NullString);
                }
            }

            foreach (var item in normalizedItems)
            {
                PortalController.Instance.UpdatePortalSetting(portalId, item.SettingName, item.Content, true, cultureCode ?? Null.NullString);
            }

            if (normalizedItems.Count > 0 || existingSettingNames.Contains(OrderSettingName))
            {
                PortalController.Instance.UpdatePortalSetting(portalId, OrderSettingName, SerializeOrder(normalizedItems), true, cultureCode ?? Null.NullString, isSecure: false);
            }
        }

        internal static List<PageHeaderTagInfo> Normalize(IEnumerable<PageHeaderTagInfo> items)
        {
            if (items == null)
            {
                return new List<PageHeaderTagInfo>();
            }

            return items
                .Where(item => item != null)
                .Select(item => new PageHeaderTagInfo
                {
                    Name = CleanName(item.Name),
                    Content = item.Content ?? string.Empty,
                })
                .Where(item => !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Content))
                .GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Last())
                .ToList();
        }

        /// <summary>Serializes the tag names in their supplied order.</summary>
        /// <param name="items">The normalized tags.</param>
        /// <returns>A JSON array of tag names.</returns>
        internal static string SerializeOrder(IEnumerable<PageHeaderTagInfo> items)
        {
            return JsonConvert.SerializeObject(items.Select(item => item.Name));
        }

        private static Dictionary<string, int> ReadOrder(string value)
        {
            var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(value))
            {
                return positions;
            }

            string[] names;
            try
            {
                names = JsonConvert.DeserializeObject<string[]>(value);
            }
            catch (JsonException)
            {
                return positions;
            }

            foreach (var name in names ?? Array.Empty<string>())
            {
                if (!string.IsNullOrEmpty(name) && !positions.ContainsKey(name))
                {
                    positions.Add(name, positions.Count);
                }
            }

            return positions;
        }

        /// <summary>
        /// Sanitizes a page header tag name. The name becomes part of a setting key and is also
        /// displayed in the UI, so it must never contain markup. This is the central choke point
        /// for every save path (tab and portal), matching the cleaning applied to other page fields.
        /// </summary>
        private static string CleanName(string name)
        {
            var trimmed = (name ?? string.Empty).Trim();
#pragma warning disable CS0618 // Type or member is obsolete
            return PortalSecurity.Instance.InputFilter(trimmed, PortalSecurity.FilterFlag.NoMarkup);
#pragma warning restore CS0618 // Type or member is obsolete
        }
    }
}
