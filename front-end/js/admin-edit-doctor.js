// Admin Edit Doctor page. Reads from adminApi and saves through the doctor
// update endpoint; this script never calls fetch. Passwords are not changed
// here — that belongs to the account owner.

(function () {
    "use strict";

    const state = { doctor: null };
    const els = {};

    function cacheElements() {
        els.form = document.getElementById("doctorForm");
        els.notice = document.getElementById("formNotice");
        els.username = document.getElementById("doctorUsername");
        els.email = document.getElementById("doctorEmail");
        els.department = document.getElementById("doctorDepartment");
        els.saveButton = document.getElementById("saveDoctorBtn");
        els.initials = document.getElementById("previewInitials");
        els.name = document.getElementById("previewName");
        els.emailPreview = document.getElementById("previewEmail");
        els.departmentPreview = document.getElementById("previewDepartment");
        els.status = document.getElementById("previewStatus");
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

        if (selected && selected.value) {
            return selected.textContent;
        }

        return (state.doctor && state.doctor.departmentName) || "Select your department";
    }

    function updatePreview() {
        const doctorName = (state.doctor && state.doctor.name) || "";
        const fallbackEmail =
            (state.doctor && state.doctor.email) || "ahmed.samy@eng.suez.edu.eg";
        const name = doctorName
            ? /^Dr\./i.test(doctorName)
                ? doctorName
                : `Dr. ${doctorName}`
            : els.username.value.trim() || "Dr. Ahmed Samy";
        const email = els.email.value.trim() || fallbackEmail;

        els.name.textContent = name;
        els.emailPreview.textContent = email;
        els.departmentPreview.textContent = departmentLabel();
        els.initials.textContent = initialsOf(name) || "AS";
    }

    function updateStatus() {
        if (!els.status || !state.doctor) {
            return;
        }

        const active = Boolean(state.doctor.emailConfirmed);

        els.status.textContent = active ? "Active" : "Pending";
        els.status.className = `admin-preview-status admin-preview-status--${
            active ? "active" : "pending"
        }`;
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
            const departments = Array.isArray(response)
                ? response
                : Array.isArray(response && response.items)
                  ? response.items
                  : Array.isArray(response && response.data)
                    ? response.data
                    : [];

            departments.forEach((department) => {
                const option = document.createElement("option");
                option.value = String(department.id);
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

    function doctorIdFromUrl() {
        return new URLSearchParams(window.location.search).get("id");
    }

    async function loadDoctor() {
        const id = doctorIdFromUrl();

        if (!id) {
            showNotice("No doctor was selected.", "error");
            els.saveButton.disabled = true;
            return;
        }

        try {
            const response = await adminApi.listDoctors();
            const doctors = Array.isArray(response) ? response : [];
            const doctor = doctors.find((item) => String(item.id) === String(id));

            if (!doctor) {
                showNotice("Doctor not found.", "error");
                els.saveButton.disabled = true;
                return;
            }

            state.doctor = doctor;
            els.username.value = doctor.name || "";
            els.email.value = doctor.email || "";

            if (doctor.departmentId) {
                els.department.value = String(doctor.departmentId);
            }

            updateStatus();
            updatePreview();
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not load the doctor.",
                "error"
            );
            els.saveButton.disabled = true;
        }
    }

    function validate() {
        const userName = els.username.value.trim();
        const email = els.email.value.trim();
        const departmentId = els.department.value;

        if (!userName || !email || !departmentId) {
            showNotice("Username, email and department are required.", "error");
            return null;
        }

        if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
            showNotice("Enter a valid email address.", "error");
            return null;
        }

        return { userName, email, departmentId: Number(departmentId) };
    }

    function setSaving(isSaving) {
        els.saveButton.disabled = isSaving;

        const label = els.saveButton.querySelector("span");

        if (label) {
            label.textContent = isSaving ? "Saving…" : "Save changes";
        }
    }

    async function submit(event) {
        event.preventDefault();
        hideNotice();

        if (!state.doctor) {
            showNotice("Doctor not found.", "error");
            return;
        }

        const data = validate();

        if (!data) {
            return;
        }

        setSaving(true);

        try {
            await adminApi.updateDoctor(state.doctor.id, data);
            state.doctor.name = data.userName;
            state.doctor.email = data.email;
            state.doctor.departmentId = data.departmentId;
            showNotice(`${data.userName} was updated.`);
        } catch (error) {
            showNotice(
                (error && error.description) || "Could not update the doctor.",
                "error"
            );
        } finally {
            setSaving(false);
        }
    }

    async function init() {
        cacheElements();

        if (!els.form) {
            return;
        }

        bindPreviewUpdates();
        els.form.addEventListener("submit", submit);
        await loadDepartments();
        await loadDoctor();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init, { once: true });
    } else {
        init();
    }
})();
