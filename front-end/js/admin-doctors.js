// Admin Doctors page: filterable, searchable, paginated doctor list.
// All backend calls go through adminApi; this script never calls fetch.

(function () {
    "use strict";

    const PAGE_SIZE = 7;
    // Figma's row avatar order: blue, purple, orange, cyan, red, green, pink.
    const AVATAR_TONES = ["", "purple", "orange", "cyan", "red", "green", "pink"];

    const els = {};
    const state = {
        doctors: [],
        filter: "all",
        query: "",
        page: 1,
    };

    function cacheElements() {
        els.result = document.getElementById("doctorsResult");
        els.pagination = document.getElementById("doctorsPagination");
        els.paginationInfo = document.getElementById("paginationInfo");
        els.pageButtons = document.getElementById("pageButtons");
        els.search = document.getElementById("doctorSearch");
        els.notice = document.getElementById("doctorNotice");
        els.chips = Array.from(document.querySelectorAll("[data-filter]"));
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

    function makeIcon(lightSrc, darkSrc) {
        const light = make("img", "theme-icon theme-icon--light");
        light.src = lightSrc;
        light.alt = "";
        light.width = 20;
        light.height = 20;

        const dark = make("img", "theme-icon theme-icon--dark");
        dark.src = darkSrc;
        dark.alt = "";
        dark.width = 20;
        dark.height = 20;

        return [light, dark];
    }

    function initialsOf(name) {
        return String(name || "")
            .trim()
            .replace(/^(Dr|Eng|Prof)\.?\s+/i, "")
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map((part) => part.charAt(0).toUpperCase())
            .join("");
    }

    function formatDate(value) {
        if (!value) {
            return "—";
        }

        const date = new Date(value);

        if (Number.isNaN(date.getTime())) {
            return "—";
        }

        return new Intl.DateTimeFormat("en-US", {
            timeZone: "UTC",
            month: "short",
            day: "2-digit",
            year: "numeric",
        }).format(date);
    }

    function statusOf(doctor) {
        return doctor && doctor.emailConfirmed ? "active" : "pending";
    }

    function counts() {
        const active = state.doctors.filter(
            (doctor) => statusOf(doctor) === "active"
        ).length;

        return {
            all: state.doctors.length,
            active,
            pending: state.doctors.length - active,
        };
    }

    function updateChips() {
        const total = counts();

        els.chips.forEach((chip) => {
            const key = chip.dataset.filter;
            chip.textContent = `${key.charAt(0).toUpperCase() + key.slice(1)} (${total[key]})`;
            chip.setAttribute(
                "aria-pressed",
                String(key === state.filter)
            );
        });
    }

    function syncFilterParam() {
        const url = new URL(window.location.href);

        if (state.filter === "all") {
            url.searchParams.delete("filter");
        } else {
            url.searchParams.set("filter", state.filter);
        }

        window.history.replaceState(null, "", url.pathname + url.search);
    }

    function setFilter(filter) {
        state.filter = filter;
        state.page = 1;
        updateChips();
        syncFilterParam();
        render();
    }

    function bindControls() {
        els.chips.forEach((chip) => {
            chip.addEventListener("click", () => setFilter(chip.dataset.filter));
        });

        els.search.addEventListener("input", () => {
            state.query = els.search.value.trim().toLowerCase();
            state.page = 1;
            render();
        });

        els.pageButtons.addEventListener("click", (event) => {
            const button = event.target.closest("[data-page]");

            if (!button || button.disabled) {
                return;
            }

            state.page = Number(button.dataset.page);
            render();

            const table = els.result.querySelector(".admin-table-wrap");

            if (table) {
                table.scrollIntoView({ block: "start", behavior: "smooth" });
            }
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

    async function deleteDoctor(id, name) {
        try {
            await adminApi.deleteDoctor(id);
            state.doctors = state.doctors.filter(
                (doctor) => String(doctor.id) !== String(id)
            );
            showNotice(`${name} was deleted.`);
            updateChips();
            render();
        } catch (error) {
            showNotice(
                (error && error.description) || `Could not delete ${name}.`,
                true
            );
        }
    }

    function bindResultActions() {
        els.result.addEventListener("click", async (event) => {
            const resend = event.target.closest("[data-resend]");

            if (resend) {
                await resendConfirmation(resend);
                return;
            }

            const remove = event.target.closest("[data-doctor-delete]");

            if (remove && window.deleteModal) {
                const name = remove.dataset.name;

                window.deleteModal.open({
                    entity: "doctor",
                    name,
                    subtitle: remove.dataset.email,
                    onConfirm: () => deleteDoctor(remove.dataset.doctorDelete, name),
                });
            }
        });
    }

    async function resendConfirmation(button) {
        if (button.disabled) {
            return;
        }

        const label = button.querySelector(".admin-action-label");
        const originalLabel = "Resend";

        button.disabled = true;
        if (label) {
            label.textContent = "Sending…";
        }

        try {
            await adminApi.resendDoctorConfirmation(button.dataset.resend);
            if (label) {
                label.textContent = "Sent";
            }
        } catch (error) {
            if (label) {
                label.textContent = "Failed";
            }
        } finally {
            window.setTimeout(() => {
                if (label) {
                    label.textContent = originalLabel;
                }
                button.disabled = false;
            }, 1800);
        }
    }

    function filteredDoctors() {
        return state.doctors.filter((doctor) => {
            if (state.filter !== "all" && statusOf(doctor) !== state.filter) {
                return false;
            }

            if (!state.query) {
                return true;
            }

            const name = String(doctor.name || "").toLowerCase();
            const email = String(doctor.email || "").toLowerCase();

            return name.includes(state.query) || email.includes(state.query);
        });
    }

    function makePersonCell(doctor, index) {
        const cell = make("td", "col-name");
        const person = make("div", "cell-person");
        const tone = AVATAR_TONES[index % AVATAR_TONES.length];
        const avatar = make(
            "span",
            `admin-avatar${tone ? ` admin-avatar--${tone}` : ""}`,
            initialsOf(doctor.name)
        );
        const text = make("div", "cell-person-text");

        text.append(
            make("p", "cell-person-name", doctor.name || "Doctor"),
            make("p", "cell-person-email", doctor.email || "—")
        );
        person.append(avatar, text);
        cell.append(person);

        return cell;
    }

    function makeActionButton(iconPair, label, className) {
        const button = make("button", `admin-btn admin-action-btn ${className}`);
        button.type = "button";
        button.append(...iconPair, make("span", "admin-action-label", label));
        return button;
    }

    function makeEditLink(doctor) {
        const link = make(
            "a",
            "admin-btn admin-btn--outline admin-action-btn"
        );
        link.href = `admin-edit-doctor.html?id=${encodeURIComponent(doctor.id)}`;
        link.append(...makeIcon(
            "./Images/admin/admin-edit-light.svg",
            "./Images/admin/admin-edit-dark.svg"
        ));
        link.append(make("span", "admin-action-label", "Edit"));
        return link;
    }

    function makeActionsCell(doctor) {
        const cell = make("td", "col-actions");
        const actions = make("div", "cell-actions");

        if (statusOf(doctor) === "pending") {
            const resend = makeActionButton(
                makeIcon(
                    "./Images/admin/resend-light.svg",
                    "./Images/admin/resend-dark.svg"
                ),
                "Resend",
                "admin-action-btn--resend"
            );
            resend.dataset.resend = doctor.id;
            actions.append(resend);
        }

        const remove = makeActionButton(
            makeIcon(
                "./Images/admin/admin-row-delete-light.svg",
                "./Images/admin/admin-row-delete-dark.svg"
            ),
            "Delete",
            "admin-action-btn--delete"
        );
        remove.dataset.doctorDelete = doctor.id;
        remove.dataset.name = doctor.name || "Doctor";
        remove.dataset.email = doctor.email || "";
        actions.append(makeEditLink(doctor), remove);

        cell.append(actions);
        return cell;
    }

    function makeDoctorRow(doctor, index) {
        const row = make("tr");
        const status = statusOf(doctor);

        const department = make("td", "col-department", doctor.departmentName || "—");
        const statusCell = make("td", "col-status");
        statusCell.append(
            make(
                "span",
                `status-pill status-pill--${status}`,
                status === "active" ? "Active" : "Pending"
            )
        );

        row.append(
            makePersonCell(doctor, index),
            department,
            statusCell,
            make("td", "col-added", formatDate(doctor.createdAtUtc)),
            makeActionsCell(doctor)
        );

        return row;
    }

    function renderTable(doctors, total, start) {
        const card = make("div", "admin-card admin-table-card");
        const wrapper = make("div", "admin-table-wrap");
        const table = make("table", "admin-table");
        const head = make("thead");
        const headRow = make("tr");
        const columns = [
            ["col-name", "NAME"],
            ["col-department", "DEPARTMENT"],
            ["col-status", "STATUS"],
            ["col-added", "ADDED"],
            ["col-actions", "ACTIONS"],
        ];

        columns.forEach(([className, label]) => {
            const th = make("th", className, label);
            th.scope = "col";
            headRow.append(th);
        });

        const body = make("tbody");
        doctors.forEach((doctor, index) => {
            body.append(makeDoctorRow(doctor, start + index));
        });

        head.append(headRow);
        table.append(head, body);
        wrapper.append(table);
        card.append(wrapper);
        els.result.replaceChildren(card);
    }

    function makePageButton(label, page, options) {
        const settings = options || {};
        const button = make(
            "button",
            `admin-page-btn${settings.modifier ? ` ${settings.modifier}` : ""}`
        );
        button.type = "button";

        if (settings.disabled) {
            button.disabled = true;
        }

        if (settings.current) {
            button.setAttribute("aria-current", "page");
        }

        if (settings.ariaLabel) {
            button.setAttribute("aria-label", settings.ariaLabel);
        }

        if (settings.iconPair) {
            button.append(...makeIcon(...settings.iconPair));
        } else {
            button.textContent = label;
        }

        if (!settings.disabled && page) {
            button.dataset.page = page;
        }

        return button;
    }

    function renderPagination(total, pages, start) {
        const end = Math.min(start + PAGE_SIZE, total);

        els.pagination.hidden = false;
        els.paginationInfo.textContent =
            `Showing ${start + 1}–${end} of ${total} ` +
            (total === 1 ? "doctor" : "doctors");

        const chevronMuted = [
            "./Images/admin/chevron-muted-light.svg",
            "./Images/admin/chevron-muted-dark.svg",
        ];
        const chevronActive = [
            "./Images/admin/chevron-active-light.svg",
            "./Images/admin/chevron-active-dark.svg",
        ];

        const buttons = [
            makePageButton("", state.page - 1, {
                modifier: "admin-page-btn--prev",
                iconPair: state.page === 1 ? chevronMuted : chevronActive,
                disabled: state.page === 1,
                ariaLabel: "Previous page",
            }),
        ];

        for (let page = 1; page <= pages; page += 1) {
            buttons.push(
                makePageButton(String(page), page, {
                    current: page === state.page,
                    ariaLabel: `Page ${page}`,
                })
            );
        }

        buttons.push(
            makePageButton("", state.page + 1, {
                modifier: "admin-page-btn--next",
                iconPair: state.page === pages ? chevronMuted : chevronActive,
                disabled: state.page === pages,
                ariaLabel: "Next page",
            })
        );

        els.pageButtons.replaceChildren(...buttons);
    }

    function makeEmptyAction(label, iconPair, href, onClick) {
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

        if (iconPair) {
            action.append(...makeIcon(...iconPair));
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
        els.pagination.hidden = true;
    }

    function renderNoDoctor() {
        renderEmptyState({
            tileClass: "admin-empty-tile--users",
            iconLight: "./Images/admin/empty-users-light.svg",
            iconDark: "./Images/admin/empty-users-dark.svg",
            title: "No doctors yet",
            description: "Add your first doctor account to get started.",
            action: makeEmptyAction(
                "Add Doctor",
                [
                    "./Images/admin/admin-add-light.svg",
                    "./Images/admin/admin-add-dark.svg",
                ],
                "admin-add-doctor.html"
            ),
        });
    }

    function renderNoResult() {
        const hasQuery = Boolean(state.query);
        const shownQuery = els.search.value.trim();
        const description = hasQuery
            ? `No doctors match “${shownQuery}”. Check the spelling or try a different name or email.`
            : "No doctors match this filter. Try a different filter.";

        renderEmptyState({
            tileClass: "admin-empty-tile--search",
            iconLight: "./Images/admin/empty-search-light.svg",
            iconDark: "./Images/admin/empty-search-dark.svg",
            title: "No results found",
            description,
            action: makeEmptyAction(
                hasQuery ? "Clear search" : "Clear filter",
                null,
                null,
                () => {
                    if (hasQuery) {
                        els.search.value = "";
                        state.query = "";
                    } else {
                        setFilter("all");
                        return;
                    }

                    state.page = 1;
                    render();
                }
            ),
        });
    }

    function renderError(error) {
        renderEmptyState({
            tileClass: "admin-empty-tile--search",
            iconLight: "./Images/admin/empty-search-light.svg",
            iconDark: "./Images/admin/empty-search-dark.svg",
            title: "Could not load doctors",
            description:
                (error && error.description) || "Please try again in a moment.",
            action: null,
        });
    }

    function render() {
        if (!state.doctors.length) {
            renderNoDoctor();
            return;
        }

        const filtered = filteredDoctors();

        if (!filtered.length) {
            renderNoResult();
            return;
        }

        const pages = Math.ceil(filtered.length / PAGE_SIZE);

        if (state.page > pages) {
            state.page = pages;
        }

        const start = (state.page - 1) * PAGE_SIZE;
        renderTable(filtered.slice(start, start + PAGE_SIZE), filtered.length, start);
        renderPagination(filtered.length, pages, start);
    }

    async function load() {
        try {
            const response = await adminApi.listDoctors();
            const doctors = Array.isArray(response)
                ? response
                : Array.isArray(response && response.doctors)
                  ? response.doctors
                  : Array.isArray(response && response.items)
                    ? response.items
                    : Array.isArray(response && response.data)
                      ? response.data
                      : [];

            state.doctors = doctors;
            updateChips();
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

        const requestedFilter = new URLSearchParams(window.location.search)
            .get("filter");

        if (requestedFilter === "pending" || requestedFilter === "active") {
            state.filter = requestedFilter;
        }

        bindControls();
        bindResultActions();
        updateChips();
        load();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
