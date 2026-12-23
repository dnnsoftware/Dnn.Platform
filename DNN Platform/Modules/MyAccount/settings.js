(function () {
    "use strict";

    function setup(list) {
        if (list.dataset.ready) return;
        list.dataset.ready = "true";

        var editor = list.closest(".myAccount-groupSettings");
        var field = editor.querySelector('input[id$="_GroupOrder"]');
        var reset = editor.querySelector(".myAccount-groupReset");
        var status = editor.querySelector('[role="status"]');
        var dragged = null;
        var pointerId = null;
        var target = null;

        function refresh() {
            var rows = Array.from(list.children);
            rows.forEach(function (row, index) {
                row.querySelector('[data-move="up"]').setAttribute("aria-disabled", index === 0);
                row.querySelector('[data-move="down"]').setAttribute("aria-disabled", index === rows.length - 1);
            });
            return rows;
        }

        function changed(row) {
            var rows = refresh();
            field.value = encodeURIComponent(rows.map(function (item) { return item.dataset.group; }).join("\n"));
            if (row) {
                var args = [row.querySelector(".myAccount-groupName").textContent, rows.indexOf(row) + 1, rows.length];
                status.textContent = status.dataset.moved.replace(/\{(\d)\}/g, function (_, i) { return args[i]; });
            } else {
                status.textContent = status.dataset.reset;
            }
        }

        list.addEventListener("click", function (event) {
            var button = event.target.closest("button[data-move]");
            if (!button || button.getAttribute("aria-disabled") === "true") return;
            var row = button.closest("tr");
            if (button.dataset.move === "up") row.previousElementSibling.before(row);
            else row.nextElementSibling.after(row);
            button.focus();
            changed(row);
        });

        reset.addEventListener("click", function () {
            Array.from(list.children).sort(function (a, b) {
                return Number(a.dataset.siteIndex) - Number(b.dataset.siteIndex);
            }).forEach(function (row) { list.appendChild(row); });
            changed(null);
        });

        function markTarget(event) {
            if (target) delete target.dataset.drop;
            var hit = document.elementFromPoint(event.clientX, event.clientY);
            target = hit && hit.closest("tr[data-group]");
            if (!target || target.parentElement !== list || target === dragged) {
                target = null;
                return;
            }
            var box = target.getBoundingClientRect();
            target.dataset.drop = event.clientY < box.top + box.height / 2 ? "before" : "after";
        }

        function endDrag() {
            if (target) delete target.dataset.drop;
            if (dragged) delete dragged.dataset.dragging;
            if (pointerId !== null && list.hasPointerCapture(pointerId)) list.releasePointerCapture(pointerId);
            target = dragged = pointerId = null;
        }

        list.addEventListener("pointerdown", function (event) {
            if (pointerId !== null || event.button !== 0 || !event.target.closest(".myAccount-groupGrip")) return;
            event.preventDefault();
            dragged = event.target.closest("tr");
            dragged.dataset.dragging = "true";
            pointerId = event.pointerId;
            list.setPointerCapture(pointerId);
        });
        list.addEventListener("pointermove", function (event) {
            if (event.pointerId === pointerId) markTarget(event);
        });
        list.addEventListener("pointerup", function (event) {
            if (event.pointerId !== pointerId) return;
            markTarget(event);
            if (target) {
                if (target.dataset.drop === "before") target.before(dragged);
                else target.after(dragged);
                changed(dragged);
            }
            endDrag();
        });
        list.addEventListener("lostpointercapture", function (event) {
            if (event.pointerId === pointerId) endDrag();
        });
        list.addEventListener("pointercancel", function (event) {
            if (event.pointerId === pointerId) endDrag();
        });
        refresh();
    }

    function initialize() {
        document.querySelectorAll(".myAccount-groupRows").forEach(setup);
    }

    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", initialize);
    else initialize();
    if (window.Sys && Sys.Application) Sys.Application.add_load(initialize);
}());
