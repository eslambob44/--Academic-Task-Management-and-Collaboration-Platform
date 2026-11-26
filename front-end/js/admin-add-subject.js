// Admin Add Subject page. All backend calls go through adminApi;
// this script never calls fetch.

(function () {
    "use strict";

    const els = {};
    const state = { departments: [] };

    function cacheElements() {
        els.form = document.getElementById("addSubjectForm");
        els.name = document.getElementById("subjectName");
        els.departments = document.getElementById("departmentCheckboxes");
        els.notice = document.getElementById("formNotice");
        els.save = document.getElementById("saveSubjectBtn");
        els.status = document.getElementById("subjectStatus");
        els.multiSelect = document.getElementById("departmentMultiSelect");
        els.selectBtn = document.getElementById("departmentSelectBtn");
        els.chips = document.getElementById("departmentChips");
        els.placeholder = document.getElementById("departmentPlaceholder");
        els.menu = document.getElementById("departmentMenu");
        els.previewInitials = document.getElementById("previewInitials");
        els.previewName = document.getElementById("previewName");
        els.previewDepartments = document.getElementById("previewDepartments");
        els.previewStatus = document.getElementById("previewStatus");
        els.previewStatusText = document.getElementById("previewStatusText");
    }

    function make(tag, className, text) {
        const element = document.createElement(tag);

        if (className) {
            element.className = className;
        }

        if (text !== undefined && text !== null) {
            element.textContent = String(text);
        }

        return element;
    }

    function showNotice(message, isError) {
        if (!els.notice) {
            return;
        }

        els.notice.className =
            "admin-notice" + (isError ? " admin-notice--error" : "");
        els.notice.textContent = message;
        els.notice.hidden = false;
    }

    function clearNotice() {
        if (!els.notice) {
            return;
        }

        els.notice.textContent = "";
        els.notice.hidden = true;
    }

    function normalizeDepartments(response) {
        if (Array.isArray(response)) {
            return response;
        }

        if (Array.isArray(response && response.items)) {
            return response.items;
        }

        if (Array.isArray(response && response.data)) {
            return response.data;
        }

        return [];
    }

    function departmentLabel(department) {
        return (
            department.name ||
            department.departmentName ||
            department.title ||
            String(department.id)
        );
    }

    function departmentOption(department) {
        const label = make("label", "admin-multiselect-option");
        const input = document.createElement("input");

        input.type = "checkbox";
        input.name = "departmentIds";
        input.value = String(department.id);

        label.append(input, make("span", "", departmentLabel(department)));
        return label;
    }

    function checkedInputs() {
        return Array.from(
            els.departments.querySelectorAll(
                'input[name="departmentIds"]:checked'
            )
        );
    }

    function departmentNameForInput(input) {
        const label = input.closest("label");
        const name = label ? label.querySelector("span") : null;

        return name ? name.textContent : String(input.value);
    }

    function checkedDepartmentNames() {
        return checkedInputs().map(departmentNameForInput).filter(Boolean);
    }

    function initialsOf(name) {
        return String(name || "")
            .trim()
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map((part) => part.charAt(0).toUpperCase())
            .join("");
    }

    function isOpen() {
        return els.status.value === "open";
    }

    function updateDepartmentChips() {
        const chips = checkedInputs().map((input) => {
            const name = departmentNameForInput(input);
            const chip = make("span", "admin-multiselect-chip");
            const remove = make("button", "admin-multiselect-chip-remove", "×");

            remove.type = "button";
            remove.setAttribute("aria-label", `Remove ${name}`);
            remove.addEventListener("click", (event) => {
                event.stopPropagation();
                input.checked = false;
                updateDepartmentChips();
                updatePreview();
            });

            chip.append(make("span", "", name), remove);
            return chip;
        });

        els.chips.replaceChildren(...chips);
        els.placeholder.hidden = chips.length > 0;
    }

    function updatePreview() {
        const name = els.name.value.trim() || "Soil Mechanics";
        const departments = checkedDepartmentNames();
        const open = isOpen();

        els.previewInitials.textContent = initialsOf(name) || "SM";
        els.previewName.textContent = name;
        els.previewDepartments.textContent = departments.length
            ? departments.join(", ")
            : "Civil";

        els.previewStatus.classList.toggle("subject-preview-status--open", open);
        els.previewStatus.classList.toggle(
            "subject-preview-status--closed",
            !open
        );
        els.previewStatusText.textContent = open ? "Open" : "Closed";
    }

    function closeMenu() {
        els.menu.hidden = true;
        els.selectBtn.setAttribute("aria-expanded", "false");
    }

    function toggleMenu() {
        const willOpen = els.menu.hidden;

        els.menu.hidden = !willOpen;
        els.selectBtn.setAttribute("aria-expanded", String(willOpen));

        if (willOpen) {
            const first = els.menu.querySelector("input");
            if (first) {
                first.focus();
            }
        }
    }

    function bindMultiSelect() {
        els.selectBtn.addEventListener("click", toggleMenu);
        els.selectBtn.addEventListener("keydown", (event) => {
            if (event.key === "Enter" || event.key === " ") {
                event.preventDefault();
                toggleMenu();
            }
        });

        els.departments.addEventListener("change", () => {
            updateDepartmentChips();
            updatePreview();
        });

        document.addEventListener("click", (event) => {
            if (!els.multiSelect.contains(event.target)) {
                closeMenu();
            }
        });

        document.addEventListener("keydown", (event) => {
            if (event.key === "Escape") {
                closeMenu();
            }
        });
    }

    async function loadDepartments() {
        try {
            const response = await departmentsApi.getAll();
            const departments = normalizeDepartments(response).filter(
                (department) => department.id !== undefined
            );

            state.departments = departments;
            els.departments.replaceChildren(...departments.map(departmentOption));
            updateDepartmentChips();
            updatePreview();
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load departments.",
                true
            );
        }
    }

    function checkedDepartmentIds() {
        return checkedInputs()
            .map((input) => Number(input.value))
            .filter((id) => Number.isFinite(id) && id > 0);
    }

    function validate() {
        const name = els.name.value.trim();

        if (!name) {
            showNotice("Subject name is required.", true);
            els.name.focus();
            return null;
        }

        const departmentIds = checkedDepartmentIds();

        if (!departmentIds.length) {
            showNotice("Select at least one department.", true);
            els.selectBtn.focus();
            return null;
        }

        return { name, departmentIds, isOpen: isOpen() };
    }

    function setSaving(isSaving) {
        els.save.disabled = isSaving;

        const label = els.save.querySelector(".admin-action-label");

        if (label) {
            label.textContent = isSaving ? "Saving…" : "Save";
        }
    }

    async function submit(event) {
        event.preventDefault();
        clearNotice();

        const data = validate();

        if (!data) {
            return;
        }

        setSaving(true);

        try {
            const subject = await adminApi.addSubject(data);
            showNotice(`${(subject && subject.name) || data.name} was added.`);
            els.name.value = "";
            els.status.value = "open";

            els.departments
                .querySelectorAll('input[name="departmentIds"]')
                .forEach((input) => {
                    input.checked = false;
                });

            updateDepartmentChips();
            updatePreview();
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not add the subject.",
                true
            );
        } finally {
            setSaving(false);
        }
    }

    function init() {
        cacheElements();

        if (!els.form) {
            return;
        }

        bindMultiSelect();
        els.form.addEventListener("submit", submit);
        els.name.addEventListener("input", updatePreview);
        els.status.addEventListener("change", updatePreview);
        loadDepartments();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
