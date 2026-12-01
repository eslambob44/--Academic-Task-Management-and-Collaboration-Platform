// Doctor Settings page: editable name, password change, theme switch and
// sign-out. All backend calls go through doctorApi; this script never calls fetch.

(function () {
    "use strict";

    const PROFILE_KEY = "profile";
    const els = {};
    let cachedProfile = null;
    let nameButtonLabel = "";
    let passwordButtonLabel = "";

    function makeToastState(toast) {
        if (!toast) {
            return null;
        }

        const dismiss = toast.querySelector(".doctor-settings-toast-dismiss");
        const state = {
            toast: toast,
            title: toast.querySelector(".doctor-settings-toast-title"),
            desc: toast.querySelector(".doctor-settings-toast-desc"),
            timer: 0,
        };

        if (dismiss) {
            dismiss.addEventListener("click", () => hideToast(state));
        }

        return state;
    }

    function cacheElements() {
        els.nameInput = document.getElementById("doctorName");
        els.updateName = document.getElementById("updateNameButton");
        els.passwordForm = document.getElementById("passwordForm");
        els.current = document.getElementById("currentPassword");
        els.next = document.getElementById("newPassword");
        els.confirm = document.getElementById("confirmPassword");
        els.save = document.getElementById("savePasswordButton");
        els.themeToggle = document.getElementById("themeToggleBtn");
        els.nameToast = makeToastState(document.getElementById("nameToast"));
        els.passwordToast = makeToastState(document.getElementById("passwordToast"));
        els.toggles = Array.from(
            document.querySelectorAll("[data-toggle-password]")
        );

        if (els.updateName) {
            nameButtonLabel = els.updateName.textContent.trim();
        }

        if (els.save) {
            passwordButtonLabel = els.save.textContent.trim();
        }
    }

    function hideToast(state) {
        if (!state || !state.toast) {
            return;
        }

        if (state.timer) {
            window.clearTimeout(state.timer);
            state.timer = 0;
        }

        state.toast.hidden = true;
    }

    function showToast(state, title, message, isError) {
        if (!state || !state.toast) {
            return;
        }

        if (state.timer) {
            window.clearTimeout(state.timer);
            state.timer = 0;
        }

        state.toast.classList.toggle("doctor-settings-toast--error", Boolean(isError));

        if (state.title) {
            state.title.textContent = title;
        }

        if (state.desc) {
            state.desc.textContent = message;
        }

        state.toast.hidden = false;
        state.timer = window.setTimeout(() => {
            state.toast.hidden = true;
            state.timer = 0;
        }, 5000);
    }

    function readProfile() {
        try {
            const raw = sessionStorage.getItem(PROFILE_KEY);
            const profile = raw ? JSON.parse(raw) : null;
            return profile && typeof profile === "object" ? profile : null;
        } catch (e) {
            return null;
        }
    }

    function saveProfile(profile) {
        cachedProfile = profile;

        try {
            sessionStorage.setItem(PROFILE_KEY, JSON.stringify(profile));
        } catch (e) {
            // Storage unavailable: the current page still uses the cached profile.
        }
    }

    async function loadProfile() {
        const cached = readProfile();

        if (cached && cached.role === "doctor") {
            cachedProfile = cached;
            return cached;
        }

        try {
            const dto = await doctorApi.getCurrent();

            if (dto) {
                const profile = { ...dto, role: "doctor" };
                saveProfile(profile);
                return profile;
            }
        } catch (e) {
            // The role guard also loads the profile; leave the field empty here.
        }

        return null;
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

    function updateSidebarProfile(name) {
        const nameNode = document.getElementById("sidebarProfileName");
        const initialsNode = document.getElementById("sidebarProfileInitials");

        if (nameNode) {
            nameNode.textContent = name;
        }

        if (initialsNode) {
            initialsNode.textContent = initialsOf(name);
        }
    }

    function nameError(name) {
        if (!name) {
            return "Name is required.";
        }

        if (name.length > 256) {
            return "Name must be 256 characters or fewer.";
        }

        if (!/[A-Z]/.test(name)) {
            return "Name must contain at least one uppercase letter.";
        }

        if (!/[a-z]/.test(name)) {
            return "Name must contain at least one lowercase letter.";
        }

        return "";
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

    function setNameBusy(isBusy) {
        if (!els.updateName) {
            return;
        }

        els.updateName.disabled = isBusy;
        els.updateName.textContent = isBusy ? "Updating..." : nameButtonLabel;
    }

    function setPasswordBusy(isBusy) {
        if (!els.save) {
            return;
        }

        els.save.disabled = isBusy;
        els.save.textContent = isBusy ? "Saving..." : passwordButtonLabel;
    }

    function bindToggles() {
        els.toggles.forEach((button) => {
            button.addEventListener("click", () => {
                const input = document.getElementById(button.dataset.togglePassword);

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

    function bindThemeSwitch() {
        if (!els.themeToggle) {
            return;
        }

        const sync = () => {
            els.themeToggle.setAttribute(
                "aria-checked",
                String(document.documentElement.classList.contains("dark"))
            );
        };

        sync();
        els.themeToggle.addEventListener("click", () => {
            // theme.js flips .dark on its own handler; read the result afterwards.
            window.setTimeout(sync, 0);
        });
    }

    async function updateName() {
        if (!els.nameInput || !els.updateName) {
            return;
        }

        const name = els.nameInput.value.trim();
        const error = nameError(name);

        if (error) {
            showToast(els.nameToast, "Name not updated", error, true);
            els.nameInput.focus();
            return;
        }

        setNameBusy(true);

        try {
            await doctorApi.changeName(name);

            if (cachedProfile) {
                cachedProfile.name = name;
                saveProfile(cachedProfile);
            }

            updateSidebarProfile(name);
            showToast(
                els.nameToast,
                "Name updated",
                "Your name was saved successfully.",
                false
            );
        } catch (error) {
            showToast(
                els.nameToast,
                "Name not updated",
                (error && error.description) || "Could not update your name.",
                true
            );
        } finally {
            setNameBusy(false);
        }
    }

    async function changePassword(event) {
        event.preventDefault();

        if (!els.current || !els.next || !els.confirm) {
            return;
        }

        const current = els.current.value;
        const next = els.next.value;
        const confirm = els.confirm.value;

        if (!current) {
            showToast(
                els.passwordToast,
                "Password not changed",
                "Current password is required.",
                true
            );
            els.current.focus();
            return;
        }

        const error = passwordError(next);

        if (error) {
            showToast(els.passwordToast, "Password not changed", error, true);
            els.next.focus();
            return;
        }

        if (next !== confirm) {
            showToast(
                els.passwordToast,
                "Password not changed",
                "Passwords do not match.",
                true
            );
            els.confirm.focus();
            return;
        }

        setPasswordBusy(true);

        try {
            await doctorApi.changePassword(current, next);

            els.current.value = "";
            els.next.value = "";
            els.confirm.value = "";
            showToast(
                els.passwordToast,
                "Password changed",
                "Your password was updated successfully.",
                false
            );
        } catch (error) {
            showToast(
                els.passwordToast,
                "Password not changed",
                (error && error.description) || "Could not change your password.",
                true
            );
        } finally {
            setPasswordBusy(false);
        }
    }

    async function init() {
        cacheElements();
        bindToggles();
        bindThemeSwitch();

        if (els.updateName) {
            els.updateName.addEventListener("click", updateName);
        }

        if (els.passwordForm) {
            els.passwordForm.addEventListener("submit", changePassword);
        }

        const profile = await loadProfile();

        if (els.nameInput && profile && profile.name) {
            els.nameInput.value = profile.name;
        }
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
