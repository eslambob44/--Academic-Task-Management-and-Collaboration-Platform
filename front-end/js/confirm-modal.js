// Shared confirmation modal utility.
// Usage:
//   confirmModal.show({ title: "Delete file?", message: "Are you sure?", confirmText: "Delete", cancelText: "Cancel" })
//     .then(confirmed => { if (confirmed) { ... } });

(function () {
    "use strict";

    const ROOT_ID = "confirmModalRoot";

    function ensureRoot() {
        let root = document.getElementById(ROOT_ID);
        if (!root) {
            root = document.createElement("div");
            root.id = ROOT_ID;
            document.body.append(root);
        }
        return root;
    }

    function show(options) {
        const settings = Object.assign({
            title: "Confirm",
            message: "Are you sure?",
            confirmText: "Confirm",
            cancelText: "Cancel",
            variant: "danger" // "danger" | "primary"
        }, options || {});

        return new Promise(function (resolve) {
            const root = ensureRoot();
            const overlay = document.createElement("div");
            overlay.className = "confirm-modal-overlay";

            const card = document.createElement("div");
            card.className = "confirm-modal-card";
            card.setAttribute("role", "dialog");
            card.setAttribute("aria-modal", "true");
            card.setAttribute("aria-labelledby", "confirmModalTitle");

            const title = document.createElement("h3");
            title.id = "confirmModalTitle";
            title.className = "confirm-modal-title";
            title.textContent = settings.title;

            const message = document.createElement("p");
            message.className = "confirm-modal-message";
            message.textContent = settings.message;

            const footer = document.createElement("div");
            footer.className = "confirm-modal-footer";

            const cancelBtn = document.createElement("button");
            cancelBtn.type = "button";
            cancelBtn.className = "confirm-modal-button confirm-modal-button--cancel";
            cancelBtn.textContent = settings.cancelText;

            const confirmBtn = document.createElement("button");
            confirmBtn.type = "button";
            confirmBtn.className = "confirm-modal-button confirm-modal-button--confirm confirm-modal-button--" + settings.variant;
            confirmBtn.textContent = settings.confirmText;

            footer.append(cancelBtn, confirmBtn);
            card.append(title, message, footer);
            overlay.append(card);
            root.append(overlay);

            // Force reflow for animation
            overlay.offsetHeight;
            overlay.classList.add("is-open");
            card.classList.add("is-open");

            function close(confirmed) {
                overlay.classList.remove("is-open");
                card.classList.remove("is-open");
                setTimeout(function () {
                    root.removeChild(overlay);
                    resolve(confirmed);
                }, 200);
            }

            cancelBtn.addEventListener("click", function () { close(false); });
            confirmBtn.addEventListener("click", function () { close(true); });
            overlay.addEventListener("click", function (e) {
                if (e.target === overlay) close(false);
            });

            // ESC key
            function onKeyDown(e) {
                if (e.key === "Escape") {
                    close(false);
                    document.removeEventListener("keydown", onKeyDown);
                }
            }
            document.addEventListener("keydown", onKeyDown);
        });
    }

    window.confirmModal = { show };
})();