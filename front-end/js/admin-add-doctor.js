// Admin Add Doctor page. All backend calls go through adminApi/departmentsApi;
// this script never calls fetch.

(function () {
    "use strict";

    const PASSWORD_PATTERN =
        /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{10,}$/;

    const els = {};

    function cacheElements() {
        els.form = document.getElementById("doctorForm");
        els.notice = document.getElementById("formNotice");
        els.username = document.getElementById("doctorUsername");
        els.email = document.getElementById("doctorEmail");
        els.department = document.getElementById("doctorDepartment");
        els.password = document.getElementById("doctorPassword");
        els.confirmPassword = document.getElementById("doctorConfirmPassword");
        els.saveButton = document.getElementById("saveDoctorBtn");
        els.initials = document.getElementById("previewInitials");
        els.name = document.getElementById("previewName");
        els.emailPreview = document.getElementById("previewEmail");
        els.departmentPreview = document.getElementById("previewDepartment");
    }

    function showNotice(message, type) {
        if (!els.notice) {
            return;
        }

        els.notice.textContent = message;
        els.notice.className = "admin-notice";

        if (type) {
            els.notice.classList.add(`admin-notice--${type}`);
        }

        els.notice.hidden = false;
    }

    function hideNotice() {
        if (els.notice) {
            els.notice.hidden = true;
        }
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

    function departmentLabel() {
        const selected = els.department.options[els.department.selectedIndex];
        return selected && selected.value ? selected.textContent : "Select your department";
    }

    function updatePreview() {
        const name = els.username.value.trim() || "Dr. Mostafa Adel";
        const email = els.email.value.trim() || "mostafa.adel@eng.suez.edu.eg";

        els.name.textContent = name;
        els.emailPreview.textContent = email;
        els.departmentPreview.textContent = departmentLabel();
        els.initials.textContent = initialsOf(name) || "MA";
    }

    function bindPasswordToggles() {
        document.querySelectorAll("[data-password-toggle]").forEach((button) => {
            button.addEventListener("click", () => {
                const input = document.getElementById(button.dataset.passwordToggle);

                if (!input) {
                    return;
                }

                const show = input.type === "password";
                input.type = show ? "text" : "password";
                button.setAttribute("aria-label", show ? "Hide password" : "Show password");
            });
        });
    }

    function bindPreviewUpdates() {
        [els.username, els.email, els.department].forEach((input) => {
            input.addEventListener("input", updatePreview);
            input.addEventListener("change", updatePreview);
        });
    }

    async function loadDepartments() {
        try {
            const response = await departmentsApi.getAll();
            const departments = Array.isArray(response) ? response : [];

            departments.forEach((department) => {
                const option = document.createElement("option");
                option.value = department.id;
                option.textContent = department.name;
                els.department.append(option);
            });
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load departments.",
                "error"
            );
        }
    }

    function validate() {
        const userName = els.username.value.trim();
        const email = els.email.value.trim();
        const departmentId = els.department.value;
        const password = els.password.value;
        const confirmPassword = els.confirmPassword.value;

        if (!userName || !email || !departmentId || !password || !confirmPassword) {
            return { message: "Complete every field before saving." };
        }

        if (!/[a-z]/.test(userName) || !/[A-Z]/.test(userName)) {
            return {
                message: "Username must include an uppercase and a lowercase letter.",
            };
        }

        if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            return { message: "Enter a valid email address." };
        }

        if (!PASSWORD_PATTERN.test(password)) {
            return {
                message: "Password must be 10+ characters with upper, lower, digit and special.",
            };
        }

        if (password !== confirmPassword) {
            return { message: "Passwords do not match." };
        }

        return {
            userName,
            email,
            departmentId,
            password,
        };
    }

    function setBusy(busy) {
        els.saveButton.disabled = busy;
        const label = els.saveButton.querySelector("span");

        if (label) {
            label.textContent = busy ? "Saving…" : "Save";
        }
    }

    async function submit(event) {
        event.preventDefault();
        hideNotice();

        const data = validate();

        if (data.message) {
            showNotice(data.message, "error");
            return;
        }

        setBusy(true);

        try {
            await adminApi.addDoctor(data);
            showNotice("Doctor account created. An activation link has been sent.", "success");
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not create the doctor account.",
                "error"
            );
        } finally {
            setBusy(false);
        }
    }

    cacheElements();
    bindPasswordToggles();
    bindPreviewUpdates();
    els.form.addEventListener("submit", submit);
    loadDepartments();
})();
