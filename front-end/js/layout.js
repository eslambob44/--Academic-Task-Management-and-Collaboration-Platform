// Shared layout loader.
//
// A page shows the shared admin layout by placing an empty placeholder with the
// component id, then loading this script from the <head>:
//
//   <div id="sidebar" data-active="doctors"></div>
//   <script src="./js/layout.js" defer></script>
//
// This script looks for every id in COMPONENTS, fetches that partial from
// components/ and injects it into the placeholder. Partial paths are resolved
// from this script's own location, so pages in a sub-folder still work.
//
// Requires http (Live Server): fetch() cannot read a partial over file://.

(function () {
    "use strict";

    const COMPONENTS = {
        sidebar: "components/sidebar.html",
        doctorSidebar: "components/doctor-sidebar.html",
        studentSidebar: "components/student-sidebar.html",
        deleteModal: "components/delete-modal.html",
    };

    const PROFILE_KEY = "profile";
    const OPEN_CLASS = "sidebar-open";

    const currentScript = document.currentScript;
    const rootUrl =
        currentScript && currentScript.src
            ? new URL("../", currentScript.src)
            : new URL("./", window.location.href);

    function readProfile() {
        try {
            const raw = sessionStorage.getItem(PROFILE_KEY);
            const profile = raw ? JSON.parse(raw) : null;
            return profile && typeof profile === "object" ? profile : null;
        } catch (e) {
            return null;
        }
    }

    // "Mostafa Adel" -> "MA"
    function initialsOf(name) {
        return String(name || "")
            .trim()
            .split(/\s+/)
            .filter(Boolean)
            .slice(0, 2)
            .map((part) => part.charAt(0).toUpperCase())
            .join("");
    }

    function setText(id, value) {
        const element = document.getElementById(id);

        if (element && value) {
            element.textContent = value;
        }
    }

    // Marks the nav item named by the placeholder's data-active attribute.
    function initSidebar(host) {
        const active = host.dataset.active;

        host.querySelectorAll("[data-nav]").forEach((link) => {
            if (active && link.dataset.nav === active) {
                link.setAttribute("aria-current", "page");
            }
        });

        const profile = readProfile();

        if (!profile) {
            return;
        }

        setText("sidebarProfileName", profile.name);
        setText("sidebarProfileEmail", profile.email);
        setText("sidebarProfileInitials", initialsOf(profile.name));
    }

    // Built here rather than in a partial because the topbar and the dim
    // overlay must sit outside the fixed #sidebar host.
    function createShellControls() {
        if (document.getElementById("sidebarOverlay")) {
            return;
        }

        const topbar = document.createElement("div");
        topbar.className = "admin-mobile-topbar";
        topbar.innerHTML = [
            '<button class="admin-menu-btn" type="button" id="adminMenuBtn"',
            ' aria-label="Open menu" aria-expanded="false" aria-controls="sidebar">',
            '<span class="admin-menu-btn-bars" aria-hidden="true">',
            "<span></span><span></span><span></span>",
            '</span><span class="admin-menu-btn-label">Menu</span></button>',
            '<span class="admin-mobile-title">' +
                (document.body.dataset.role === "doctor"
                    ? "UniTask Doctor"
                    : document.body.dataset.role === "student"
                      ? "UniTask Student"
                      : "UniTask Admin") +
                "</span>",
        ].join("");

        const overlay = document.createElement("div");
        overlay.id = "sidebarOverlay";
        overlay.className = "sidebar-overlay";
        overlay.setAttribute("aria-hidden", "true");

        document.body.insertBefore(topbar, document.body.firstChild);
        document.body.appendChild(overlay);
    }

    function setDrawer(open) {
        document.body.classList.toggle(OPEN_CLASS, open);

        const menuButton = document.getElementById("adminMenuBtn");

        if (menuButton) {
            menuButton.setAttribute("aria-expanded", String(open));
        }
    }

    function closeDrawer(returnFocus) {
        if (!document.body.classList.contains(OPEN_CLASS)) {
            return;
        }

        setDrawer(false);

        if (returnFocus) {
            const menuButton = document.getElementById("adminMenuBtn");

            if (menuButton) {
                menuButton.focus();
            }
        }
    }

    // Delegated listeners work even though the sidebar is injected later.
    function initDrawer() {
        document.addEventListener("click", (event) => {
            if (!(event.target instanceof Element)) {
                return;
            }

            if (event.target.closest("#adminMenuBtn")) {
                setDrawer(true);
                const closeButton = document.getElementById("sidebarClose");

                if (closeButton) {
                    closeButton.focus();
                }
            } else if (
                event.target.closest(
                    "#sidebarClose, #sidebarOverlay, .sidebar-nav"
                )
            ) {
                closeDrawer(true);
            }
        });

        document.addEventListener("keydown", (event) => {
            if (event.key === "Escape") {
                closeDrawer(true);
            }
        });

        const desktop = window.matchMedia("(min-width: 901px)");
        desktop.addEventListener("change", (event) => {
            if (event.matches) {
                closeDrawer(false);
            }
        });
    }

    const INITIALIZERS = {
        sidebar: initSidebar,
        doctorSidebar: initSidebar,
        studentSidebar: initSidebar,
    };

    async function loadComponent(name, host) {
        host.setAttribute("aria-busy", "true");

        try {
            const url = new URL(COMPONENTS[name], rootUrl);
            const response = await fetch(url, { cache: "no-store" });

            if (!response.ok) {
                throw new Error(`${COMPONENTS[name]} returned ${response.status}`);
            }

            host.innerHTML = await response.text();

            if (INITIALIZERS[name]) {
                INITIALIZERS[name](host);
            }
        } catch (error) {
            console.error(`[layout] could not load "${name}":`, error);
        } finally {
            host.removeAttribute("aria-busy");
        }
    }

    function start() {
        if (window.location.protocol === "file:") {
            console.error(
                "[layout] shared components need a server (http://). Open the page through Live Server."
            );
            return;
        }

        Object.keys(COMPONENTS).forEach((name) => {
            const host = document.getElementById(name);

            if (!host) {
                return;
            }

            // Applied before the fetch so the shell column exists on first paint.
            if (name === "sidebar" || name === "doctorSidebar" || name === "studentSidebar") {
                document.body.classList.add("has-sidebar");
                createShellControls();
                initDrawer();
            }

            loadComponent(name, host);
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", start, { once: true });
    } else {
        start();
    }
})();
