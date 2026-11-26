// Shared logout handler for role-protected pages.
// Requires token-store.js and api-core.js, plus the route module of the
// signed-in role. Any [data-logout] button signs the user out locally even
// when the server cannot be reached.

(function () {
    "use strict";

    let inFlight = false;

    async function logout() {
        if (inFlight) {
            return;
        }

        inFlight = true;

        try {
            const role = tokenStore.getUserRole();

            if (role) {
                await apiLogout(role);
            }
        } catch (error) {
            // Local sign-out still happens in finally.
        } finally {
            tokenStore.clear();
            window.location.assign("index.html");
        }
    }

    document.addEventListener("click", (event) => {
        if (
            event.target instanceof Element &&
            event.target.closest("[data-logout]")
        ) {
            event.preventDefault();
            logout();
        }
    });
})();
