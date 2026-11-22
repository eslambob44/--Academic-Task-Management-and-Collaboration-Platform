// Client-side role guard.
//
// Protect a page by giving its <body> a role and loading this script in the
// <head>, before the page renders:
//
//   <body data-role="admin">
//   <script src="./js/role-guard.js"></script>   <!-- in <head> -->
//
// The guard reads "userRole" from sessionStorage. When the session has no role
// yet, the page's own data-role selects which getCurrent endpoint to call, and
// that endpoint's authorization confirms the user really has the role. When no
// profile is cached the call result is stored under "profile" and "userRole" is
// rewritten. On a failed profile call or a role mismatch, the page body is
// replaced with the body of forbidden.html.

(function () {
    "use strict";

    const ROLE_KEY = "userRole";
    const PROFILE_KEY = "profile";
    const KNOWN_ROLES = ["student", "doctor", "admin"];
    const FORBIDDEN_PAGE = "forbidden.html";
    const FORBIDDEN_TITLE = "403 - Forbidden | UniTask";

    const PROFILE_LOADERS = {
        student: () =>
            typeof studentApi !== "undefined" ? studentApi.getCurrent : null,
        doctor: () =>
            typeof doctorApi !== "undefined" ? doctorApi.getCurrent : null,
        admin: () =>
            typeof adminApi !== "undefined" ? adminApi.getCurrent : null,
    };

    // Hide the page until the role check has finished, so protected content
    // never appears for a moment before being replaced.
    document.documentElement.style.visibility = "hidden";

    function showPage() {
        document.documentElement.style.visibility = "";
    }

    function readCachedProfile() {
        const raw = sessionStorage.getItem(PROFILE_KEY);

        if (!raw) {
            return null;
        }

        try {
            const profile = JSON.parse(raw);
            return profile && typeof profile === "object" ? profile : null;
        } catch {
            return null;
        }
    }

    // Returns the profile for the given role, fetching it when it is not cached.
    async function loadProfile(role) {
        const cached = readCachedProfile();

        if (cached && cached.role === role) {
            sessionStorage.setItem(ROLE_KEY, role);
            return cached;
        }

        const resolve = PROFILE_LOADERS[role];
        const getCurrent = resolve ? resolve() : null;

        if (!getCurrent) {
            return null;
        }

        let dto = null;

        try {
            dto = await getCurrent();
        } catch {
            return null;
        }

        if (!dto) {
            return null;
        }

        const profile = { ...dto, role };

        sessionStorage.setItem(PROFILE_KEY, JSON.stringify(profile));
        sessionStorage.setItem(ROLE_KEY, role);

        return profile;
    }

    // The role to verify with. When the session has no role yet, the page's own
    // role is used: it picks the getCurrent endpoint, and that endpoint is
    // authorized for the role, so a 401/403 there means the user lacks it.
    function resolveSessionRole(requiredRole) {
        const role = sessionStorage.getItem(ROLE_KEY);

        return role && KNOWN_ROLES.includes(role) ? role : requiredRole;
    }

    // Copies the stylesheets and inline styles of the forbidden page so the
    // swapped-in body keeps its styling.
    function copyStyles(sourceDocument) {
        const knownHrefs = new Set(
            Array.from(
                document.querySelectorAll('link[rel="stylesheet"]'),
                (link) => link.getAttribute("href")
            )
        );

        sourceDocument
            .querySelectorAll('link[rel="stylesheet"], style')
            .forEach((node) => {
                if (node.tagName === "LINK") {
                    const href = node.getAttribute("href");

                    if (!href || knownHrefs.has(href)) {
                        return;
                    }

                    knownHrefs.add(href);
                }

                document.head.appendChild(document.importNode(node, true));
            });
    }

    function showFallbackForbidden() {
        document.body.innerHTML = "";

        const main = document.createElement("main");
        main.style.cssText =
            "display:flex;flex-direction:column;align-items:center;gap:12px;" +
            "padding:48px;text-align:center;font-family:Roboto,sans-serif;";

        const code = document.createElement("span");
        code.style.cssText = "font-size:72px;font-weight:700;line-height:1;";
        code.textContent = "403";

        const title = document.createElement("h1");
        title.style.cssText = "font-size:24px;font-weight:700;";
        title.textContent = "Forbidden";

        const text = document.createElement("p");
        text.style.cssText = "font-size:14px;";
        text.textContent = "You do not have permission to view this page.";

        main.append(code, title, text);
        document.body.appendChild(main);
        document.title = FORBIDDEN_TITLE;
    }

    async function showForbidden() {
        try {
            const response = await fetch(FORBIDDEN_PAGE, { cache: "no-store" });

            if (!response.ok) {
                throw new Error(`forbidden.html returned ${response.status}`);
            }

            const parsed = new DOMParser().parseFromString(
                await response.text(),
                "text/html"
            );

            if (!parsed.body) {
                throw new Error("forbidden.html has no body");
            }

            copyStyles(parsed);

            const newBody = document.importNode(parsed.body, true);
            document.body.replaceWith(newBody);
            document.title = parsed.title || FORBIDDEN_TITLE;
        } catch {
            showFallbackForbidden();
        } finally {
            showPage();
        }
    }

    async function guard() {
        const requiredRole = document.body.dataset.role;

        if (!requiredRole) {
            showPage();
            return;
        }

        if (!KNOWN_ROLES.includes(requiredRole)) {
            await showForbidden();
            return;
        }

        const role = resolveSessionRole(requiredRole);

        const profile = await loadProfile(role);

        if (!profile || profile.role !== requiredRole) {
            await showForbidden();
            return;
        }

        showPage();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", guard, { once: true });
    } else {
        guard();
    }
})();
