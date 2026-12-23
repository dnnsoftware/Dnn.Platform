# My Account layouts

In **Module Settings → Layout template**, choose **Standard** or **Compact** and select **Update**. Standard uses `Templates/Default.html` and is the default. Compact uses `Razor/_Compact.cshtml` for a narrower form with tighter spacing and a distinct tab bar.

Both layouts support tabs, accordion and single sections. Switching layouts keeps the selected sections and profile groups. The picker hides when only one layout is available. Even DNN superusers cannot edit or upload templates through the module.

## Multiple modules on one page

When a page has two or more My Account modules, a page manager can choose **Module Settings → Primary My Account module**. Account and Profile links try that module first, then the next accessible module that offers the requested section. **Automatic (module order)** uses the page's module order.

To show Communications only once, clear **Communications** under **Account sections** in the other modules. If you keep it enabled in several modules, saving preferences updates the other panels for the same member without replacing unsaved edits. Unsubscribing refreshes each list in its own sort order.

## Deploy a Razor layout

Razor runs with the application's privileges. Give write access to trusted deployment accounts only. The application needs read access to the templates. A DNN role alone does not grant filesystem access.

1. Copy `Razor/_Compact.cshtml` to a new file such as `_Member.cshtml` in source control. Give the wrapper its own CSS class and style it in your site's stylesheet. Upgrades can replace the bundled files.
2. Review and test the change as application code. Deploy it to every web server through your normal release process or secure file transfer. Keep `Razor/web.config` in place to block direct web requests.
3. Reopen **Module Settings** and select the new layout. Each placement stores a choice scoped to the shared folder or the current site.

| Availability | Example path relative to the DNN application |
| --- | --- |
| All sites | `DesktopModules/MyAccount/Razor/_Member.cshtml` |
| Site with portal ID 7 | `DesktopModules/MyAccount/Razor/7/_Member.cshtml` |

Use an underscore, a name of 1–60 letters, digits, spaces, underscores or hyphens starting with a letter or digit, and the extension `.cshtml`. Reserve these folders for selectable layouts. Startup files, `_Layout.cshtml`, and names beginning with `_Draft-` or `_Layout-` are excluded. Portal home directories support restricted HTML slot layouts under `MyAccount/Templates/` only. Site folders scope the picker and do not sandbox Razor code.

## Keep account links working

The [Compact template](Razor/_Compact.cshtml) calls `Model.Navigation()` and loops over `Model.Sections`. The module supplies controls, localized labels and placement-specific anchor IDs through `Model.Section`.

Render each enabled section exactly once. Use `Model.Photo()`, `Model.Summary()` and `Model.Title()` for optional content. If you supply your own panel markup, use `Model.SectionBody(section)` inside an element with `id="@Model.SectionId(section)"`. Use `Model.Label(section)` for the localized heading and `Model.Presentation` for the selected mode (`tabs`, `accordion` or `single`).

Replacing a file under the same name updates every placement using it without a settings save. Test a signed-in account and profile link, both display modes, and a single enabled section. Verify that a direct request to the file returns HTTP 404. To roll back, redeploy the last reviewed version or select **Standard**.

When a selected file is missing, links try another eligible placement or the classic editor. A direct visit uses the bundled HTML layout. The same fallback layout applies when Razor rendering throws or the rendered sections differ from the enabled sections.

## Earlier development builds

The module ignores markup saved by the earlier editor. Review and deploy any layouts you want to keep as files. Remove old sample files from the Razor folder during deployment if you no longer want them to appear in the picker. Select **Standard** before retiring a selected file.
