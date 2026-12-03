// Small helpers for the whole website. No libraries, no network: plain JavaScript.
(function() {
    "use strict";

    // ---- 1. Long names scroll like an LED sign while you point at them (the .marquee boxes) ----
    function setupMarquees() {
        document.querySelectorAll(".marquee").forEach(function(box) {
            var text = box.firstElementChild;
            if (!text) { return; }

            function measure() { box.classList.toggle("is-long", text.scrollWidth > box.clientWidth + 1); }
            measure();
            window.addEventListener("resize", measure);

            box.addEventListener("mouseenter", function() {
                var shift = text.scrollWidth - box.clientWidth;            // how much of the name is hidden
                if (shift > 1) {
                    box.style.setProperty("--shift", shift + "px");
                    box.style.setProperty("--dur", Math.max(2, shift / 45) + "s");   // longer names scroll for longer
                    box.classList.add("scrolling");
                }
            });
            box.addEventListener("mouseleave", function() { box.classList.remove("scrolling"); });
        });
    }

    // ---- 2. "Expand all" / "Collapse all" on the course page ----
    function setupFolderButtons() {
        function setAll(open) { document.querySelectorAll("details[data-folder]").forEach(function(d) { d.open = open; }); }
        var openBtn = document.querySelector("[data-folders-open]");
        var closeBtn = document.querySelector("[data-folders-close]");
        if (openBtn) { openBtn.addEventListener("click", function() { setAll(true); }); }
        if (closeBtn) { closeBtn.addEventListener("click", function() { setAll(false); }); }
    }

    // ---- 3. The colour picker of the course form, and its live preview ----
    function textOn(hex) {                       // white or dark text, whichever is easier to read (same rule as ThemeColors.TextOn)
        var m = /^#([0-9a-f]{6})$/i.exec(hex);
        if (!m) { return "#ffffff"; }
        function channel(i) {
            var c = parseInt(m[1].substr(i, 2), 16) / 255;
            return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
        }
        var lum = 0.2126 * channel(0) + 0.7152 * channel(2) + 0.0722 * channel(4);
        return (1.05 / (lum + 0.05)) >= ((lum + 0.05) / 0.06) ? "#ffffff" : "#0b1b2b";
    }

    function setupColorPicker() {
        var picker = document.querySelector("[data-color-picker]");
        var preview = document.querySelector("[data-course-preview]");
        if (!picker || !preview) { return; }

        var customRadio = picker.querySelector("[data-custom-radio]");
        var customInput = picker.querySelector("[data-custom-input]");

        function paint(hex) {
            preview.style.setProperty("--c", hex);
            preview.style.setProperty("--ct", textOn(hex));
        }

        picker.addEventListener("change", function(e) {
            if (e.target.matches("input[type=radio]")) { paint(e.target.value); }
        });

        if (customInput && customRadio) {
            customInput.addEventListener("input", function() {          // any colour of the colour picker
                customRadio.value = customInput.value;
                customRadio.checked = true;
                paint(customInput.value);
            });
        }

        // the preview shows the code and title while you type them
        var code = document.getElementById("Code");
        var title = document.getElementById("Title");
        var codeOut = preview.querySelector("[data-preview-code]");
        var titleOut = preview.querySelector("[data-preview-title]");
        if (code && codeOut) { code.addEventListener("input", function() { codeOut.textContent = code.value || "CODE"; }); }
        if (title && titleOut) { title.addEventListener("input", function() { titleOut.textContent = title.value || "Course title"; }); }
    }

    // ---- 4. "Finished on the same day" hides the finish date ----
    function setupSameDay() {
        var box = document.querySelector("[data-sameday]");
        var wrap = document.querySelector("[data-end-wrap]");
        if (!box || !wrap) { return; }

        function update() {
            wrap.classList.toggle("d-none", box.checked);
            if (box.checked) {
                var end = wrap.querySelector("input[type=date]");
                if (end) { end.value = ""; }
            }
        }
        box.addEventListener("change", update);
        update();
    }

    // ---- 5. The Folder dropdown shows only the folders of the chosen course ----
    function setupFolderFilter() {
        var course = document.querySelector("[data-course-select]");
        var folder = document.querySelector("[data-folder-select]");
        if (!course || !folder) { return; }

        function filter() {
            var id = course.value;
            Array.prototype.forEach.call(folder.options, function(option) {
                if (!option.dataset.course) { return; }                    // keep "(no folder)"
                var show = option.dataset.course === id;
                option.hidden = !show;
                option.disabled = !show;
            });
            var chosen = folder.selectedOptions[0];
            if (chosen && chosen.dataset.course && chosen.dataset.course !== id) { folder.value = ""; }
        }
        course.addEventListener("change", filter);
        filter();
    }

    // ---- 6. The score badge of the project form changes colour while you type ----
    function setupScorePreview() {
        var score = document.querySelector("[data-score]");
        var total = document.querySelector("[data-total]");
        var badge = document.querySelector("[data-score-preview]");
        if (!score || !total || !badge) { return; }

        var classes = ["score-none", "score-green", "score-lime", "score-yellow", "score-orange", "score-red"];

        function update() {
            var s = parseFloat(score.value);
            var t = parseFloat(total.value);
            badge.classList.remove.apply(badge.classList, classes);

            if (isNaN(s) || isNaN(t) || t <= 0) {
                badge.classList.add("score-none");
                badge.textContent = "Not scored";
                return;
            }

            var percent = s / t * 100;
            badge.classList.add(percent >= 90 ? "score-green" : percent >= 75 ? "score-lime" :
                percent >= 65 ? "score-yellow" : percent >= 50 ? "score-orange" : "score-red");
            badge.textContent = s + " / " + t + "  (" + (Math.round(percent * 10) / 10) + "%)";
        }
        score.addEventListener("input", update);
        total.addEventListener("input", update);
        update();
    }

    document.addEventListener("DOMContentLoaded", function() {
        setupMarquees();
        setupFolderButtons();
        setupColorPicker();
        setupSameDay();
        setupFolderFilter();
        setupScorePreview();
    });
})();