// Admin Edit Subject page. Reads the subject from the API list, then updates it
// through adminApi; this script never calls fetch.

(function () {
    "use strict";

    const els = {};
    const state = { subject: null, departments: [] };

    function cacheElements() {
        els.form = document.getElementById("editSubjectForm");
        els.name = document.getElementById("editSubjectName");
        els.departments = document.getElementById("editDepartmentCheckboxes");
        els.notice = document.getElementById("editNotice");
        els.save = document.getElementById("editSaveBtn");
        els.status = document.getElementById("editSubjectStatus");
        els.multiSelect = document.getElementById("editDepartmentMultiSelect");
        els.selectBtn = document.getElementById("editDepartmentSelectBtn");
        els.chips = document.getElementById("editDepartmentChips");
        els.placeholder = document.getElementById(
            "editDepartmentPlaceholder"
        );
        els.menu = document.getElementById("editDepartmentMenu");
        els.previewInitials = document.getElementById("editPreviewInitials");
        els.previewName = document.getElementById("editPreviewName");
        els.previewDepartments = document.getElementById(
            "editPreviewDepartments"
        );
        els.previewStatus = document.getElementById("editPreviewStatus");
        els.previewStatusText = document.getElementById(
            "editPreviewStatusText"
        );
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

    function normalizeSubjects(response) {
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

    function subjectDepartmentFallback() {
        if (!state.subject) {
            return "";
        }

        const names = Array.isArray(state.subject.departmentNames)
            ? state.subject.departmentNames.filter(Boolean)
            : [];

        if (names.length) {
            return names.join(", ");
        }

        const ids = Array.isArray(state.subject.departmentIds)
            ? state.subject.departmentIds
            : [];

        return ids.length ? ids.map(String).join(", ") : "";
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
        const name =
            els.name.value.trim() ||
            (state.subject && state.subject.name) ||
            "Embedded Systems";
        const departments = checkedDepartmentNames();
        const fallback = subjectDepartmentFallback();
        const open = isOpen();

        els.previewInitials.textContent = initialsOf(name) || "ES";
        els.previewName.textContent = name;
        els.previewDepartments.textContent = departments.length
            ? departments.join(", ")
            : fallback || "Computer & Control, Communications & Electronics";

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
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load departments.",
                true
            );
        }
    }

    function subjectIdFromUrl() {
        return new URLSearchParams(window.location.search).get("id");
    }

    async function loadSubject() {
        const id = subjectIdFromUrl();

        if (!id) {
            showNotice("No subject was selected.", true);
            els.save.disabled = true;
            return;
        }

        try {
            const response = await adminApi.listSubjects();
            const subjects = normalizeSubjects(response);
            const subject = subjects.find(
                (item) => String(item.id) === String(id)
            );

            if (!subject) {
                showNotice("Subject not found.", true);
                els.save.disabled = true;
                return;
            }

            state.subject = subject;
            els.name.value = subject.name || "";
            els.status.value = subject.isOpen ? "open" : "closed";
            updatePreview();
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load the subject.",
                true
            );
            els.save.disabled = true;
        }
    }

    function selectDepartments() {
        if (!state.subject) {
            return;
        }

        const ids = Array.isArray(state.subject.departmentIds)
            ? state.subject.departmentIds.map(String)
            : [];
        const selected = new Set(ids);

        els.departments
            .querySelectorAll('input[name="departmentIds"]')
            .forEach((input) => {
                input.checked = selected.has(input.value);
            });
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
            label.textContent = isSaving ? "Saving…" : "Save changes";
        }
    }

    async function submit(event) {
        event.preventDefault();
        clearNotice();

        if (!state.subject) {
            showNotice("Subject not found.", true);
            return;
        }

        const data = validate();

        if (!data) {
            return;
        }

        setSaving(true);

        try {
            const updated = await adminApi.updateSubject(state.subject.id, data);

            if (updated && updated.id !== undefined) {
                state.subject = updated;
            } else {
                state.subject = {
                    ...state.subject,
                    name: data.name,
                    departmentIds: data.departmentIds,
                    isOpen: data.isOpen,
                };
            }

            updatePreview();
            showNotice(`${data.name} was updated.`);
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not update the subject.",
                true
            );
        } finally {
            setSaving(false);
        }
    }

    async function init() {
        cacheElements();

        if (!els.form) {
            return;
        }

        bindMultiSelect();
        els.form.addEventListener("submit", submit);
        els.name.addEventListener("input", updatePreview);
        els.status.addEventListener("change", updatePreview);

        await Promise.all([loadSubject(), loadDepartments()]);
        selectDepartments();
        updateDepartmentChips();
        updatePreview();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
