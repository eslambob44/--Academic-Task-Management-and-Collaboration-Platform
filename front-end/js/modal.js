// Shared delete-confirmation controller.
//
// The dialog markup comes from components/delete-modal.html, injected by
// layout.js into <div id="deleteModal"></div>. This script owns opening,
// closing, focus handling and the confirm callback; pages only supply data.
//
//   deleteModal.setConfirmHandler(fn);          // once, per page
//   deleteModal.open({ entity: "doctor", name, subtitle, onConfirm });
//
// Buttons with data-delete are wired by delegation, so they work even when
// they are added later by a page script.

(function () {
    "use strict";

    const ENTITY_TEXT = {
        doctor: {
            title: "Delete doctor",
            description: "Are you sure you want to delete this doctor?",
        },
        subject: {
            title: "Delete subject",
            description: "Are you sure you want to delete this subject?",
        },
    };

    const FOCUSABLE =
        'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

    let pageConfirmHandler = null;
    let confirmHandler = null;
    let lastFocused = null;
    let listenersBound = false;

    function getParts() {
        const backdrop = document.getElementById("deleteModalBackdrop");

        if (!backdrop) {
            return null;
        }

        const dialog = backdrop.querySelector(".modal-dialog");
        const cancel = document.getElementById("deleteModalCancel");
        const confirm = document.getElementById("deleteModalConfirm");

        if (!dialog || !cancel || !confirm) {
            return null;
        }

        return { backdrop, dialog, cancel, confirm };
    }

    function setText(id, value) {
        const element = document.getElementById(id);

        if (element) {
            element.textContent = value || "";
        }
    }

    function isOpen() {
        const backdrop = document.getElementById("deleteModalBackdrop");
        return Boolean(backdrop && !backdrop.hidden);
    }

    function close() {
        const parts = getParts();

        if (!parts) {
            return;
        }

        parts.backdrop.hidden = true;
        document.body.classList.remove("modal-open");
        confirmHandler = null;

        if (lastFocused && document.contains(lastFocused)) {
            lastFocused.focus();
        }
        lastFocused = null;
    }

    function confirmDelete() {
        const handler = confirmHandler || pageConfirmHandler;

        close();

        if (typeof handler === "function") {
            handler();
        }
    }

    function onKeyDown(event) {
        if (!isOpen()) {
            return;
        }

        const parts = getParts();

        if (!parts) {
            return;
        }

        if (event.key === "Escape") {
            event.preventDefault();
            close();
            return;
        }

        if (event.key !== "Tab") {
            return;
        }

        const focusable = Array.from(parts.dialog.querySelectorAll(FOCUSABLE));

        if (!focusable.length) {
            return;
        }

        const first = focusable[0];
        const last = focusable[focusable.length - 1];

        if (event.shiftKey && document.activeElement === first) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
            event.preventDefault();
            first.focus();
        }
    }

    function bindListeners() {
        if (listenersBound) {
            return;
        }

        document.addEventListener("keydown", onKeyDown);

        document.addEventListener("click", (event) => {
            const parts = getParts();

            if (parts && event.target === parts.backdrop) {
                close();
                return;
            }

            const cancel = event.target.closest("#deleteModalCancel");

            if (cancel) {
                close();
                return;
            }

            const confirm = event.target.closest("#deleteModalConfirm");

            if (confirm) {
                confirmDelete();
                return;
            }

            const trigger = event.target.closest("[data-delete]");

            if (trigger) {
                open({
                    entity: trigger.dataset.entity,
                    name: trigger.dataset.name,
                    subtitle: trigger.dataset.subtitle,
                });
            }
        });

        listenersBound = true;
    }

    function open(options) {
        const parts = getParts();

        if (!parts) {
            console.error(
                '[modal] #deleteModalBackdrop was not found. Add <div id="deleteModal"></div> to the page and load js/layout.js.'
            );
            return;
        }

        const settings = options || {};
        const entity = ENTITY_TEXT[settings.entity] ? settings.entity : "doctor";
        const text = ENTITY_TEXT[entity];

        setText("deleteModalTitle", text.title);
        setText("deleteModalDescription", text.description);
        setText("deleteModalItemName", settings.name);
        setText("deleteModalItemMeta", settings.subtitle);

        confirmHandler =
            typeof settings.onConfirm === "function"
                ? settings.onConfirm
                : pageConfirmHandler;

        lastFocused = document.activeElement;
        parts.backdrop.hidden = false;
        document.body.classList.add("modal-open");
        bindListeners();
        parts.cancel.focus();
    }

    // Bind now so [data-delete] buttons work without a prior open() call.
    bindListeners();

    window.deleteModal = {
        open,
        close,
        setConfirmHandler(handler) {
            pageConfirmHandler = typeof handler === "function" ? handler : null;
        },
    };
})();
