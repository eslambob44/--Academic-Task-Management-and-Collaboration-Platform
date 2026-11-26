// Admin Subjects page: searchable, filterable card grid loaded from the API.
// All backend calls go through adminApi; this script never calls fetch.

(function () {
    "use strict";

    const els = {};
    const state = {
        subjects: [],
        query: "",
        department: "all",
    };

    function cacheElements() {
        els.result = document.getElementById("subjectsResult");
        els.search = document.getElementById("subjectSearch");
        els.filters = document.getElementById("subjectFilters");
        els.notice = document.getElementById("subjectNotice");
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

    function makeIcon(lightSrc, darkSrc, className, size) {
        const dimension = size || 20;
        const light = make(
            "img",
            `theme-icon theme-icon--light${className ? ` ${className}` : ""}`
        );
        light.src = lightSrc || "";
        light.alt = "";
        light.width = dimension;
        light.height = dimension;

        const dark = make(
            "img",
            `theme-icon theme-icon--dark${className ? ` ${className}` : ""}`
        );
        dark.src = darkSrc || lightSrc || "";
        dark.alt = "";
        dark.width = dimension;
        dark.height = dimension;

        return [light, dark];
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

    function mapSubject(dto) {
        const departmentNames = Array.isArray(dto.departmentNames)
            ? dto.departmentNames.filter(Boolean)
            : [];

        return {
            id: dto.id,
            name: dto.name || "Subject",
            departmentIds: Array.isArray(dto.departmentIds)
                ? dto.departmentIds
                : [],
            department: departmentNames.length
                ? departmentNames.join(", ")
                : "—",
            isOpen: Boolean(dto.isOpen),
        };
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

    function filteredSubjects() {
        return state.subjects.filter((subject) => {
            const department = String(subject.department || "");
            const departmentIds = Array.isArray(subject.departmentIds)
                ? subject.departmentIds.map(String)
                : [];

            if (
                state.department !== "all" &&
                !departmentIds.includes(state.department)
            ) {
                return false;
            }

            if (!state.query) {
                return true;
            }

            const name = String(subject.name || "").toLowerCase();

            return (
                name.includes(state.query) || department.toLowerCase().includes(state.query)
            );
        });
    }

    function makeSubjectCard(subject) {
        const card = make("article", "subject-card");
        const tile = make("span", "subject-card-tile", initialsOf(subject.name));

        const heading = make("div", "subject-card-heading");
        heading.append(make("p", "subject-card-title", subject.name));

        const department = make("div", "subject-card-department");
        department.append(
            ...makeIcon(
                "./Images/admin/subject-department-light.svg",
                "./Images/admin/subject-department-dark.svg",
                "subject-card-department-icon",
                14
            ),
            make("p", "", subject.department)
        );
        heading.append(department);

        const actions = make("div", "subject-card-actions");

        const stateLabel = subject.isOpen ? "Open" : "Closed";
        const status = make(
            "span",
            `subject-card-status subject-card-status--${subject.isOpen ? "open" : "closed"}`
        );
        status.append(make("span", "subject-card-status-dot"), make("span", "", stateLabel));

        const buttons = make("div", "subject-card-buttons");

        const edit = make("a", "subject-action subject-action--edit");
        edit.href = `admin-edit-subject.html?id=${encodeURIComponent(subject.id)}`;
        edit.setAttribute("aria-label", `Edit ${subject.name}`);
        edit.append(
            ...makeIcon(
                "./Images/admin/subject-edit-light.svg",
                "./Images/admin/subject-edit-dark.svg"
            ),
            make("span", "", "Edit")
        );

        const remove = make("button", "subject-action subject-action--delete");
        remove.type = "button";
        remove.dataset.subjectDelete = String(subject.id);
        remove.dataset.name = subject.name;
        remove.dataset.department = subject.department;
        remove.setAttribute("aria-label", `Delete ${subject.name}`);
        remove.append(
            ...makeIcon(
                "./Images/admin/subject-delete-light.svg",
                "./Images/admin/subject-delete-dark.svg"
            ),
            make("span", "", "Delete")
        );

        buttons.append(edit, remove);
        actions.append(status, buttons);
        card.append(tile, heading, make("span", "subject-card-divider"), actions);
        return card;
    }

    function renderCards(subjects) {
        const grid = make("div", "subject-grid");
        subjects.forEach((subject) => grid.append(makeSubjectCard(subject)));
        els.result.replaceChildren(grid);
    }

    function makeEmptyAction(label, href, onClick) {
        const action = make(
            href ? "a" : "button",
            "admin-btn admin-btn--primary admin-empty-action"
        );

        if (href) {
            action.href = href;
        } else {
            action.type = "button";
            action.addEventListener("click", onClick);
        }

        action.append(make("span", "", label));
        return action;
    }

    function renderEmptyState(options) {
        const card = make("div", "admin-empty-state");
        const tile = make("span", `admin-empty-tile ${options.tileClass}`);
        tile.append(...makeIcon(options.iconLight, options.iconDark));
        card.append(
            tile,
            make("p", "admin-empty-title", options.title),
            make("p", "admin-empty-description", options.description)
        );

        if (options.action) {
            card.append(options.action);
        }

        els.result.replaceChildren(card);
    }

    function renderNoSubject() {
        renderEmptyState({
            tileClass: "admin-empty-tile--users",
            iconLight: "./Images/admin/empty-users-light.svg",
            iconDark: "./Images/admin/empty-users-dark.svg",
            title: "No subjects yet",
            description: "Add a subject to get started.",
            action: makeEmptyAction("Add Subject", "admin-add-subject.html", null),
        });
    }

    function renderNoResult() {
        const shownQuery = els.search.value.trim();
        const description = shownQuery
            ? `No subjects match “${shownQuery}”. Check the spelling or try a different name or department.`
            : "No subjects match this filter. Try a different department or search term.";

        renderEmptyState({
            tileClass: "admin-empty-tile--search",
            iconLight: "./Images/admin/empty-search-light.svg",
            iconDark: "./Images/admin/empty-search-dark.svg",
            title: "No results found",
            description,
            action: makeEmptyAction("Clear search", null, () => {
                els.search.value = "";
                state.query = "";
                state.department = "all";
                updateChips();
                render();
            }),
        });
    }

    function renderError(error) {
        renderEmptyState({
            tileClass: "admin-empty-tile--search",
            iconLight: "./Images/admin/empty-search-light.svg",
            iconDark: "./Images/admin/empty-search-dark.svg",
            title: "Could not load subjects",
            description:
                (error && error.description) || "Please try again in a moment.",
            action: makeEmptyAction("Try again", null, loadSubjects),
        });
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

    function updateChips() {
        if (!els.filters) {
            return;
        }

        els.filters.querySelectorAll("[data-department-id]").forEach((chip) => {
            const active = chip.dataset.departmentId === state.department;
            chip.setAttribute("aria-pressed", active ? "true" : "false");
        });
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

    async function loadDepartments() {
        try {
            const response = await departmentsApi.getAll();
            const departments = normalizeDepartments(response);
            const chips = departments
                .filter((department) => department.id !== undefined)
                .map((department) => {
                    const chip = make(
                        "button",
                        "admin-filter-chip",
                        department.name || "Department"
                    );
                    chip.type = "button";
                    chip.dataset.departmentId = String(department.id);
                    chip.setAttribute("aria-pressed", "false");
                    return chip;
                });

            els.filters.append(...chips);
            updateChips();
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load departments.",
                true
            );
        }
    }

    function bindControls() {
        els.search.addEventListener("input", () => {
            state.query = els.search.value.trim().toLowerCase();
            render();
        });

        els.filters.addEventListener("click", (event) => {
            const chip = event.target.closest("[data-department-id]");

            if (!chip) {
                return;
            }

            state.department = chip.dataset.departmentId;
            updateChips();
            render();
        });
    }

    async function deleteSubject(id, name) {
        try {
            await adminApi.deleteSubject(id);
            state.subjects = state.subjects.filter(
                (subject) => String(subject.id) !== String(id)
            );
            showNotice(`${name} was deleted.`);
            render();
        } catch (error) {
            showNotice(
                (error && error.description) || `Could not delete ${name}.`,
                true
            );
        }
    }

    function bindResultActions() {
        els.result.addEventListener("click", (event) => {
            const remove = event.target.closest("[data-subject-delete]");

            if (!remove || !window.deleteModal) {
                return;
            }

            const name = remove.dataset.name;

            window.deleteModal.open({
                entity: "subject",
                name,
                subtitle: remove.dataset.department,
                onConfirm: () => deleteSubject(remove.dataset.subjectDelete, name),
            });
        });
    }

    function render() {
        if (!state.subjects.length) {
            renderNoSubject();
            return;
        }

        const filtered = filteredSubjects();

        if (!filtered.length) {
            renderNoResult();
            return;
        }

        renderCards(filtered);
    }

    async function loadSubjects() {
        try {
            const response = await adminApi.listSubjects();
            state.subjects = normalizeSubjects(response).map(mapSubject);
            render();
        } catch (error) {
            renderError(error);
        }
    }

    function init() {
        cacheElements();

        if (!els.result) {
            return;
        }

        bindControls();
        bindResultActions();
        loadDepartments();
        loadSubjects();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
