// Admin Settings page: read-only identity plus a working change-password form.
// All backend calls go through adminApi; this script never calls fetch.

(function () {
    "use strict";

    const els = {};

    function cacheElements() {
        els.form = document.getElementById("settingsForm");
        els.current = document.getElementById("currentPassword");
        els.next = document.getElementById("newPassword");
        els.confirm = document.getElementById("confirmPassword");
        els.notice = document.getElementById("settingsNotice");
        els.save = document.getElementById("changePasswordBtn");
        els.toggles = Array.from(
            document.querySelectorAll("[data-toggle-password]")
        );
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

    function passwordError(password) {
        if (password.length < 10) {
            return "Password must be at least 10 characters long.";
        }

        if (!/[A-Z]/.test(password)) {
            return "Password must contain at least one uppercase letter.";
        }

        if (!/[a-z]/.test(password)) {
            return "Password must contain at least one lowercase letter.";
        }

        if (!/[0-9]/.test(password)) {
            return "Password must contain at least one digit.";
        }

        if (!/[^a-zA-Z0-9]/.test(password)) {
            return "Password must contain at least one special character.";
        }

        return "";
    }

    function validate() {
        const current = els.current.value;

        if (!current) {
            showNotice("Current password is required.", true);
            els.current.focus();
            return false;
        }

        const next = els.next.value;
        const error = passwordError(next);

        if (error) {
            showNotice(error, true);
            els.next.focus();
            return false;
        }

        if (next !== els.confirm.value) {
            showNotice("Passwords do not match.", true);
            els.confirm.focus();
            return false;
        }

        return true;
    }

    function setSaving(isSaving) {
        els.save.disabled = isSaving;

        const label = els.save.querySelector(".admin-action-label");

        if (label) {
            label.textContent = isSaving ? "Changing…" : "Change Password";
        }
    }

    function bindToggles() {
        els.toggles.forEach((button) => {
            button.addEventListener("click", () => {
                const input = document.getElementById(
                    button.dataset.togglePassword
                );

                if (!input) {
                    return;
                }

                const reveal = input.type === "password";
                input.type = reveal ? "text" : "password";
                button.setAttribute(
                    "aria-label",
                    reveal ? "Hide password" : "Show password"
                );
            });
        });
    }

    function bindSwitches() {
        document.querySelectorAll("[data-setting-switch]").forEach((button) => {
            button.addEventListener("click", () => {
                const checked = button.getAttribute("aria-checked") === "true";
                button.setAttribute("aria-checked", String(!checked));
            });
        });

        const themeSwitch = document.getElementById("themeToggleBtn");

        if (!themeSwitch) {
            return;
        }

        const syncThemeSwitch = () => {
            themeSwitch.setAttribute(
                "aria-checked",
                String(document.documentElement.classList.contains("dark"))
            );
        };

        syncThemeSwitch();
        themeSwitch.addEventListener("click", () => {
            window.setTimeout(syncThemeSwitch, 0);
        });
    }

    async function submit(event) {
        event.preventDefault();
        clearNotice();

        if (!validate()) {
            return;
        }

        setSaving(true);

        try {
            await adminApi.changePassword({
                currentPassword: els.current.value,
                newPassword: els.next.value,
            });

            els.current.value = "";
            els.next.value = "";
            els.confirm.value = "";
            showNotice("Password changed successfully.");
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not change the password.",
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

        bindToggles();
        bindSwitches();
        els.form.addEventListener("submit", submit);
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
