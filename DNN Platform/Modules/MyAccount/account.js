(function ($) {
    "use strict";
    function setupSections(root) {
        if (root.dataset.sectionsReady) return;
        root.dataset.sectionsReady = "true";

        var panels = Array.from(root.querySelectorAll(".myAccount-panel"));
        var display = root.dataset.display;
        if (display === "single" || !panels.length) return;

        var field = root.querySelector("input[id$='_SelectedSection']");
        // A successful DNN save can redirect to a fresh GET without the fragment or posted fields.
        var storageKey = "Dnn.MyAccount:" + window.location.pathname + ":" + field.id + ":" + display;
        var remembered = "";
        try {
            remembered = sessionStorage.getItem(storageKey) || "";
        } catch (error) {
            // Embedded sites can disable browser storage.
        }
        var nav = root.querySelector(".myAccount-navigation");
        var isTabs = display === "tabs";
        // A custom view can supply its own navigation. Only enhance complete module widgets.
        var headings = panels.map(function (panel) { return panel.querySelector(".myAccount-heading"); });
        var tabs = panels.map(function (panel) { return document.getElementById(panel.id + "-tab"); });
        if (isTabs && (!nav || tabs.some(function (tab) { return !tab || !nav.contains(tab); }))) return;
        if (!isTabs && panels.some(function (panel, i) { return !headings[i] || !panel.querySelector(".myAccount-body"); })) return;
        var controls = panels.map(function (panel, i) {
            if (isTabs) {
                var tab = tabs[i];
                tab.setAttribute("role", "tab");
                tab.setAttribute("aria-controls", panel.id);
                panel.setAttribute("role", "tabpanel");
                panel.setAttribute("aria-labelledby", tab.id);
                return tab;
            }

            var heading = headings[i];
            var button = heading.querySelector("button");
            if (!button) {
                button = document.createElement("button");
                button.type = "button";
                button.textContent = heading.textContent;
                heading.replaceChildren(button);
            }
            button.setAttribute("aria-controls", panel.id + "-body");
            return button;
        });

        if (isTabs) nav.setAttribute("role", "tablist");
        function select(sectionId, updateUrl) {
            panels.forEach(function (panel, i) {
                var active = panel.id === sectionId;
                if (isTabs) {
                    panel.hidden = !active;
                    controls[i].setAttribute("aria-selected", String(active));
                    controls[i].tabIndex = active ? 0 : -1;
                } else {
                    panel.querySelector(".myAccount-body").hidden = !active;
                    controls[i].setAttribute("aria-expanded", String(active));
                }
            });
            field.value = sectionId;
            try {
                sessionStorage.setItem(storageKey, sectionId);
            } catch (error) {
                // The hidden field still carries the selection on regular postbacks.
            }
            if (updateUrl) {
                var url = new URL(window.location.href);
                url.hash = sectionId;
                window.history.replaceState(window.history.state, "", url);
            }
        }

        function fromHash() {
            var target = document.getElementById(window.location.hash.slice(1));
            var panel = target && target.closest(".myAccount-panel");
            if (panels.indexOf(panel) === -1) return false;
            select(panel.id, false);
            return true;
        }

        controls.forEach(function (control, i) {
            control.addEventListener("click", function (event) {
                event.preventDefault();
                var id = panels[i].id;
                select(!isTabs && field.value === id ? "" : id, true);
            });
            if (!isTabs) return;
            control.addEventListener("keydown", function (event) {
                var delta = getComputedStyle(nav).direction === "rtl" ? -1 : 1;
                var index;
                switch (event.key) {
                    case "ArrowRight": index = (i + delta + panels.length) % panels.length; break;
                    case "ArrowLeft": index = (i - delta + panels.length) % panels.length; break;
                    case "Home": index = 0; break;
                    case "End": index = panels.length - 1; break;
                    default: return;
                }
                event.preventDefault();
                select(panels[index].id, true);
                controls[index].focus();
            });
        });

        if (!fromHash()) {
            var saved = panels.find(function (panel) { return panel.id === (field.value || remembered); });
            select(saved ? saved.id : isTabs ? panels[0].id : "", false);
        }
        root.addEventListener("invalid", function (event) {
            var panel = event.target.closest(".myAccount-panel");
            if (panel) select(panel.id, false);
        }, true);
    }

    function setupProfileVisibility(widget) {
        var row = widget.closest(".dnnFormItem");
        var radios = Array.from(widget.querySelectorAll("input[type=radio]"));
        var selected = radios.find(function (radio) { return radio.checked; });
        if (!row || !selected) return;

        var fieldLabel = row.querySelector(".dnnLabel label [id]");
        var caption = document.createElement("label");
        var select = document.createElement("select");
        select.id = row.id + "-audience";
        select.name = selected.name;
        caption.id = select.id + "-label";
        caption.htmlFor = select.id;
        caption.textContent = widget.closest("[data-visible-to]").dataset.visibleTo;
        if (fieldLabel) select.setAttribute("aria-labelledby", caption.id + " " + fieldLabel.id);

        radios.forEach(function (radio) {
            select.add(new Option(radio.closest("li").textContent.trim(), radio.value, radio.defaultChecked, radio.checked));
        });

        var control = document.createElement("div");
        control.className = "myAccount-visibility";
        control.append(caption, select);

        var audience = document.createElement("div");
        widget.querySelectorAll("input[type=checkbox]").forEach(function (box) {
            var label = document.createElement("label");
            var text = box.closest("li").textContent.trim();
            box.removeAttribute("aria-label");
            label.append(box, document.createTextNode(text));
            audience.append(label);
        });
        if (audience.childElementCount) {
            function updateAudience() { audience.hidden = select.value !== "3"; }
            audience.className = "myAccount-audience";
            updateAudience();
            select.addEventListener("change", updateAudience);
            control.append(audience);
        }

        widget.replaceWith(control);
    }

    function setupPhotoPicker(scope) {
        if (scope.classList.contains("myAccount-photoPicker")) return;
        var strings = scope.closest("[data-photo-upload]").dataset;
        var input = scope.querySelector(".normalFileUpload");
        var zone = scope.querySelector(".dnnFileUploadDropZone");
        var fileCombo = scope.querySelector(".file.dnnDropDownList");
        var marker = zone && zone.querySelector("span");
        var fileRow = fileCombo && fileCombo.closest(".dnnFormItem");
        var folder = scope.querySelector(".dnnFileUploadFolder");
        var progressBar = scope.querySelector(".ui-progressbar");
        var profile = scope.closest(".dnnProfile");
        if (!input || !marker || !fileRow || !folder || !progressBar || !profile) return;

        var upload = document.createElement("button");
        upload.type = "button";
        upload.className = "myAccount-upload";
        upload.textContent = strings.photoUpload;
        upload.addEventListener("click", function () { input.click(); });
        input.multiple = false;
        input.accept = strings.photoAccept;

        var preview = document.createElement("div");
        preview.className = "myAccount-photoPreview";
        preview.setAttribute("aria-hidden", "true");
        marker.textContent = strings.photoEmpty;
        preview.append(marker);
        var existing = zone.querySelector("img");
        if (existing) preview.prepend(existing);

        var actions = document.createElement("div");
        actions.className = "myAccount-photoActions";
        var hint = document.createElement("small");
        hint.textContent = strings.photoDrop;
        actions.append(upload, hint);
        zone.append(preview, actions);

        var library = document.createElement("details");
        library.className = "myAccount-photoLibrary";
        var summary = document.createElement("summary");
        summary.textContent = strings.photoLibrary;
        library.append(summary);
        folder.hidden = !!folder.querySelector(".aspNetDisabled");
        library.append(folder, fileRow);

        var status = document.createElement("small");
        status.className = "myAccount-photoStatus";
        status.setAttribute("role", "status");
        scope.replaceChildren(zone, input, progressBar.parentElement, status, library);
        scope.classList.add("myAccount-photoPicker");

        $(input).on("fileuploaddrop", function (event, data) {
            if (data.files.length > 1 || upload.disabled) {
                status.textContent = upload.disabled ? strings.photoBusy : strings.photoSingle;
                event.preventDefault();
            }
        }).on("fileuploadstart", function () {
            upload.disabled = true;
            status.textContent = strings.photoBusy;
        }).on("fileuploaddone", function () {
            status.textContent = strings.photoReady;
        }).on("fileuploadfail", function () {
            status.textContent = strings.photoFailed;
        }).on("fileuploadstop", function () {
            upload.disabled = false;
        });
        profile.addEventListener("click", function (event) {
            if (upload.disabled && event.target.closest("a[id$='_cmdUpdate']")) {
                event.preventDefault();
                event.stopImmediatePropagation();
                status.textContent = strings.photoBusy;
            }
        }, true);
    }

    function setupCommunicationPanels(panel) {
        var table = panel.querySelector(".subscription-table-container table");
        if (table) {
            var empty = document.createElement("p");
            empty.className = "myAccount-emptySubscriptions";
            empty.textContent = panel.dataset.emptySubscriptions;
            empty.setAttribute("data-bind", "visible: !isLoading() && totalCount() === 0");
            table.setAttribute("data-bind", "visible: totalCount() > 0");
            table.before(empty);
            var help = table.closest("fieldset").querySelector(".dnnFormMessage");
            if (help) help.setAttribute("data-bind", "visible: totalCount() > 0");
        }

        panel.querySelectorAll("h2.dnnFormSectionHead").forEach(function (heading) {
            var fields = heading.nextElementSibling;
            if (!fields || fields.tagName !== "FIELDSET") return;
            var details = document.createElement("details");
            details.className = "myAccount-communicationGroup";
            details.open = true;
            var summary = document.createElement("summary");
            summary.textContent = heading.textContent.trim();
            heading.replaceWith(details);
            fields.style.removeProperty("display");
            details.append(summary, fields);
        });
    }

    function initialize() {
        document.querySelectorAll(".myAccount [data-photo-upload] .dnnFormItem[id$='_Photo'] > .dnnFileUploadScope").forEach(setupPhotoPicker);
        document.querySelectorAll(".myAccount [data-visible-to] .dnnFormVisibility").forEach(setupProfileVisibility);
        document.querySelectorAll(".myAccount").forEach(setupSections);
        $(".myAccount [data-subscriptions]").each(function () {
            if (!window.ko.dataFor(this)) {
                var panel = this;
                $(panel).find("[id]").filter(function () {
                    return this.id.indexOf(panel.id.split("_SubscriptionsPanel")[0]) !== 0;
                }).each(function () {
                    var previous = this.id;
                    this.id = panel.id + "_" + previous;
                    this.setAttribute("data-subscription-id", previous);
                    $(panel).find("label[for]").filter(function () {
                        return this.htmlFor === previous;
                    }).attr("for", this.id);
                });
                setupCommunicationPanels(panel);
                new window.Subscription(window.ko, JSON.parse(this.getAttribute("data-subscriptions")), this.id);
            }
        });
    }

    window.addEventListener("hashchange", function () {
        var target = document.getElementById(window.location.hash.slice(1));
        var panel = target && target.closest(".myAccount-panel");
        if (!panel) return;
        var tab = document.getElementById(panel.id + "-tab");
        var button = panel.querySelector(".myAccount-heading button[aria-expanded='false']");
        if (tab || button) (tab || button).click();
    });
    $(initialize);
    if (window.Sys && Sys.Application) {
        Sys.Application.add_load(initialize);
    }

    $(document).on("click", ".myAccount .myAccount-updateVanity", function (event) {
        event.preventDefault();
        var panel = $(this).closest("[data-module]");
        var field = panel.find("input[type=text]");
        var framework = $.ServicesFramework(Number(panel.attr("data-module")));
        $.ajax({
            type: "POST",
            url: framework.getServiceRoot("InternalServices") + "ProfileService/UpdateVanityUrl",
            data: { url: field.val() },
            beforeSend: framework.setModuleHeaders
        }).done(function (result) {
            if (result.Result === "warning") {
                window.alert(result.Message);
                field.val(result.SuggestedUrl).trigger("focus");
            } else {
                window.location.reload();
            }
        }).fail(function () {
            window.alert(panel.attr("data-error"));
        });
    });
}(jQuery));
