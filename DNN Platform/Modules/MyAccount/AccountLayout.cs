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
    using System.Text.RegularExpressions;
    using System.Web.UI;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>Binds validated layout slots to live Web Forms controls.</summary>
    internal sealed class AccountLayout
    {
        /// <summary>Resource file for section labels and member-facing messages.</summary>
        internal const string Resources = "~/DesktopModules/MyAccount/App_LocalResources/View.ascx.resx";

        /// <summary>Identifies sections whose outer markup is supplied by the Razor view.</summary>
        internal const string BodyPrefix = "body-";

        /// <summary>File name of the standard slot layout.</summary>
        internal const string DefaultName = "Default.html";

        /// <summary>Identifies a deployed Razor layout in placement settings.</summary>
        internal const string RazorPrefix = "razor:";

        /// <summary>Identifies a Razor layout available to all sites.</summary>
        internal const string SharedRazorPrefix = RazorPrefix + "shared:";

        /// <summary>Supported section names in their default display order.</summary>
        internal static readonly string[] Sections = { "account", "profile", "security", "communications" };
        private const int MaxMarkupLength = 16000;
        private static readonly string[] Wrappers = { "div", "aside", "section", "header", "footer" };
        private static readonly string[] ReservedRazorNames = { "AppStart", "PageStart", "ViewStart", "Layout" };
        private readonly XElement root;
        private readonly string[] fragments;
        private readonly string[] slots;

        /// <summary>Initializes a new instance of the <see cref="AccountLayout"/> class from slot markup.</summary>
        /// <param name="markup">XML containing wrapper elements and named slots.</param>
        internal AccountLayout(string markup)
        {
            using (var reader = XmlReader.Create(new StringReader(markup), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = MaxMarkupLength,
                XmlResolver = null,
            }))
            {
                this.root = XElement.Load(reader);
            }

            var slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in this.root.DescendantsAndSelf())
            {
                if (node.Ancestors().Skip(32).Any())
                {
                    throw new FormatException("Layout wrappers are nested too deeply.");
                }

                if (node.Name == "slot")
                {
                    var name = (string)node.Attribute("name");
                    if (node.HasElements || node.Value.Trim().Length != 0 || node.Attributes().Count() != 1
                        || !(Sections.Contains(name) || name == "title" || name == "photo" || name == "summary" || name == "navigation")
                        || !slots.Add(name))
                    {
                        throw new FormatException("Invalid or repeated layout slot.");
                    }
                }
                else if (node.Name.Namespace != XNamespace.None || !Wrappers.Contains(node.Name.LocalName)
                    || node.Attributes().Any(a => a.Name != "class")
                    || node.Nodes().OfType<XText>().Any(t => !string.IsNullOrWhiteSpace(t.Value)))
                {
                    throw new FormatException("Unsupported layout element or attribute.");
                }
            }

            if (!Sections.Any(slots.Contains))
            {
                throw new FormatException("A layout must include an account section.");
            }

            this.slots = this.root.DescendantsAndSelf("slot").Select(s => (string)s.Attribute("name")).ToArray();
        }

        /// <summary>Initializes a new instance of the <see cref="AccountLayout"/> class from rendered Razor output.</summary>
        /// <param name="rendered">HTML emitted by the Razor view.</param>
        /// <param name="enabled">Sections that the layout must render exactly once.</param>
        internal AccountLayout(string rendered, string[] enabled)
        {
            const string markers = "<!--dnn-account:(navigation|title|summary|photo|(?:body-)?(?:account|profile|security|communications))-->";
            this.fragments = Regex.Split(rendered, markers, RegexOptions.CultureInvariant);
            var names = this.fragments.Where((part, index) => index % 2 == 1).ToArray();
            this.HasTemplatePanels = names.Any(name => name.StartsWith(BodyPrefix, StringComparison.Ordinal));
            this.slots = names.Select(name => name.StartsWith(BodyPrefix, StringComparison.Ordinal) ? name.Substring(BodyPrefix.Length) : name).ToArray();
            if (enabled.Length == 0 || !new HashSet<string>(this.SectionOrder, StringComparer.Ordinal).SetEquals(enabled)
                || this.slots.Distinct().Count() != this.slots.Length)
            {
                throw new FormatException("Render every enabled section exactly once and use each layout helper at most once.");
            }
        }

        /// <summary>Gets a value indicating whether the layout supplies its own section panels.</summary>
        internal bool HasTemplatePanels { get; }

        /// <summary>Gets a value indicating whether the layout includes a navigation slot.</summary>
        internal bool HasNavigation => this.slots.Contains("navigation");

        /// <summary>Gets the section names in template order.</summary>
        internal IEnumerable<string> SectionOrder => this.slots.Where(Sections.Contains);

        /// <summary>Lists bundled and portal slot layouts, giving the portal copy precedence.</summary>
        /// <param name="modulePath">Physical module directory.</param>
        /// <param name="portalPath">Physical home directory of the current site.</param>
        /// <returns>Template paths keyed by file name.</returns>
        internal static SortedDictionary<string, string> Files(string modulePath, string portalPath)
        {
            var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var directory in new[] { Path.Combine(modulePath, "Templates"), Path.Combine(portalPath, "MyAccount", "Templates") })
            {
                if (Directory.Exists(directory))
                {
                    foreach (var path in Directory.EnumerateFiles(directory, "*.html", SearchOption.TopDirectoryOnly))
                    {
                        files[Path.GetFileName(path)] = path;
                    }
                }
            }

            return files;
        }

        /// <summary>Reads a size-limited slot layout from disk.</summary>
        /// <param name="path">Physical path to the slot template.</param>
        /// <returns>The validated slot layout.</returns>
        internal static AccountLayout FromFile(string path)
        {
            using (var reader = File.OpenText(path))
            {
                var buffer = new char[MaxMarkupLength + 1];
                var length = reader.ReadBlock(buffer, 0, buffer.Length);
                if (length > MaxMarkupLength)
                {
                    throw new FormatException("Layout markup is too long.");
                }

                return new AccountLayout(new string(buffer, 0, length));
            }
        }

        /// <summary>Lists deployed views in the shared folder and this site's folder only.</summary>
        /// <param name="modulePath">Physical module directory.</param>
        /// <param name="portalId">ID of the current site.</param>
        /// <returns>Application-relative paths keyed by the selection stored on the placement.</returns>
        internal static SortedDictionary<string, string> RazorFiles(string modulePath, int portalId)
        {
            var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var razor = new DirectoryInfo(Path.Combine(modulePath, "Razor"));
            if (!razor.Exists || razor.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return files;
            }

            var site = portalId.ToString(CultureInfo.InvariantCulture);
            foreach (var scope in new[] { string.Empty, site })
            {
                var directory = scope.Length == 0 ? razor : new DirectoryInfo(Path.Combine(razor.FullName, scope));
                if (!directory.Exists || directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                var prefix = scope.Length == 0 ? SharedRazorPrefix : RazorPrefix + scope + ":";
                var root = "~/DesktopModules/MyAccount/Razor/" + (scope.Length == 0 ? string.Empty : scope + "/");
                foreach (var file in directory.EnumerateFiles("_*.cshtml", SearchOption.TopDirectoryOnly))
                {
                    if (file.Attributes.HasFlag(FileAttributes.ReparsePoint)
                        || !Regex.IsMatch(file.Name, @"\A_[\p{L}\p{Nd}][\p{L}\p{Nd} _-]{0,59}\.cshtml\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        continue;
                    }

                    // Never promote a framework file or a draft or layout from the previous editor.
                    var name = Path.GetFileNameWithoutExtension(file.Name).Substring(1);
                    if (ReservedRazorNames.Contains(name, StringComparer.OrdinalIgnoreCase)
                        || name.StartsWith("Draft-", StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith("Layout-", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    files.Add(prefix + name, root + file.Name);
                }
            }

            return files;
        }

        /// <summary>Resolves link targets without executing Razor on the referring page.</summary>
        /// <param name="choice">Layout identifier stored in the placement settings.</param>
        /// <param name="modulePath">Physical module directory.</param>
        /// <param name="portalPath">Physical home directory of the current site.</param>
        /// <param name="portalId">ID of the current site.</param>
        /// <returns>Supported sections, or no targets for an unavailable Razor layout.</returns>
        internal static string[] NavigationSections(string choice, string modulePath, string portalPath, int portalId)
        {
            if (choice?.StartsWith(RazorPrefix, StringComparison.Ordinal) == true)
            {
                // Both the deployed view and its bundled fallback must include all enabled sections.
                return RazorFiles(modulePath, portalId).ContainsKey(choice) ? Sections : Array.Empty<string>();
            }

            return ReadSlots(choice, modulePath, portalPath).SectionOrder.ToArray();
        }

        /// <summary>Resolves a slot layout and falls back to the bundled layout when necessary.</summary>
        /// <param name="choice">Layout identifier stored in the placement settings.</param>
        /// <param name="modulePath">Physical module directory.</param>
        /// <param name="portalPath">Physical home directory of the current site.</param>
        /// <returns>The resolved account layout.</returns>
        internal static AccountLayout ReadSlots(string choice, string modulePath, string portalPath)
        {
            try
            {
                if (Files(modulePath, portalPath).TryGetValue(choice ?? DefaultName, out var path))
                {
                    return FromFile(path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is XmlException || ex is FormatException)
            {
                DotNetNuke.Services.Exceptions.Exceptions.LogException(ex);
            }

            return FromFile(Path.Combine(modulePath, "Templates", DefaultName));
        }

        /// <summary>Writes the layout and delegates each slot to the control renderer.</summary>
        /// <param name="writer">Writer for the module response.</param>
        /// <param name="renderSlot">Callback that renders a named Web Forms control.</param>
        internal void Render(HtmlTextWriter writer, Action<string> renderSlot)
        {
            if (this.fragments != null)
            {
                for (int i = 0; i < this.fragments.Length; i++)
                {
                    if (i % 2 == 0)
                    {
                        writer.Write(this.fragments[i]);
                    }
                    else
                    {
                        renderSlot(this.fragments[i]);
                    }
                }

                return;
            }

            RenderNode(this.root, writer, renderSlot);
        }

        private static void RenderNode(XElement node, HtmlTextWriter writer, Action<string> renderSlot)
        {
            if (node.Name == "slot")
            {
                renderSlot((string)node.Attribute("name"));
                return;
            }

            var css = (string)node.Attribute("class");
            if (css != null)
            {
                writer.AddAttribute(HtmlTextWriterAttribute.Class, css, true);
            }

            writer.RenderBeginTag(node.Name.LocalName);
            foreach (var child in node.Elements())
            {
                RenderNode(child, writer, renderSlot);
            }

            writer.RenderEndTag();
        }
    }
}
