// Shared add/edit assignment modal.
//
// The markup is built here so the subject page and the detail page behave the
// same way. Pages call:
//
//   assignmentModal.openAdd({
//     enrolledSubjectId: 4,
//     subjectName: "Software Engineering",
//     onSaved: ({ assignment }) => { ... },
//   });
//
//   assignmentModal.openEdit({
//     assignment,               // GET /api/doctor/assignments/{id} response
//     subjectName: "Software Engineering",
//     onSaved: ({ assignment }) => { ... },
//   });
//
// Every backend request goes through doctorApi (js/doctor-api.js); this file
// never calls fetch.
//
// Backend facts this modal obeys:
// - upload first (POST /api/doctor/files, one uploadId for every file), then
//   create the assignment with that uploadId;
// - 10 files maximum, 25 MB each;
// - the name cannot be edited (PUT does not accept it);
// - the deadline must be in the future, and on edit not earlier than the
//   stored deadline.

(function () {
    "use strict";

    const ROOT_ID = "assignmentModalRoot";
    const MAX_FILES = 10;
    const MAX_FILE_BYTES = 26214400;
    const ALLOWED_EXTENSIONS = [
        "jpg",
        "jpeg",
        "png",
        "gif",
        "webp",
        "pdf",
        "doc",
        "docx",
        "xls",
        "xlsx",
        "ppt",
        "pptx",
        "txt",
        "zip",
    ];
    const MAX_NAME_LENGTH = 200;
    const MAX_DESCRIPTION_LENGTH = 2000;

    const SUBMISSION_TYPES = [
        { label: "File", value: "File" },
        { label: "Images", value: "Image" },
    ];

    let activeDialog = null;

    // --- Small helpers -------------------------------------------------

    function make(tag, className, text) {
        const node = document.createElement(tag);

        if (className) {
            node.className = className;
        }

        if (text !== undefined && text !== null) {
            node.textContent = text;
        }

        return node;
    }

    function extensionOf(fileName) {
        const dot = fileName.lastIndexOf(".");

        return dot < 0 ? "" : fileName.slice(dot + 1).toLowerCase();
    }

    function formatSize(bytes) {
        if (typeof bytes !== "number" || !Number.isFinite(bytes) || bytes < 0) {
            return "";
        }

        if (bytes >= 1024 * 1024) {
            const megabytes = bytes / (1024 * 1024);
            return `${megabytes >= 10 ? Math.round(megabytes) : megabytes.toFixed(1)} MB`;
        }

        if (bytes >= 1024) {
            return `${Math.round(bytes / 1024)} KB`;
        }

        return `${bytes} B`;
    }

    function makeUploadId() {
        if (window.crypto && typeof window.crypto.randomUUID === "function") {
            return window.crypto.randomUUID();
        }

        const bytes = new Uint8Array(16);

        if (window.crypto && typeof window.crypto.getRandomValues === "function") {
            window.crypto.getRandomValues(bytes);
        } else {
            for (let index = 0; index < bytes.length; index += 1) {
                bytes[index] = Math.floor(Math.random() * 256);
            }
        }

        bytes[6] = (bytes[6] & 0x0f) | 0x40;
        bytes[8] = (bytes[8] & 0x3f) | 0x80;

        const hex = Array.from(bytes, (value) => value.toString(16).padStart(2, "0")).join("");

        return [
            hex.slice(0, 8),
            hex.slice(8, 12),
            hex.slice(12, 16),
            hex.slice(16, 20),
            hex.slice(20),
        ].join("-");
    }

    function pad(value) {
        return String(value).padStart(2, "0");
    }

    function parseUtc(isoValue) {
        if (!isoValue) return new Date(NaN);
        const s = String(isoValue).trim();
        return new Date(s.endsWith("Z") ? s : s + "Z");
    }

    // "2026-12-02T23:59:00Z" -> { date: "2026-12-02", time: "23:59" } in local time.
    function splitDeadline(isoValue) {
        if (typeof isoValue !== "string" || isoValue === "") {
            return { date: "", time: "" };
        }

        const parsed = parseUtc(isoValue);

        if (Number.isNaN(parsed.getTime())) {
            return { date: "", time: "" };
        }

        return {
            date: `${parsed.getFullYear()}-${pad(parsed.getMonth() + 1)}-${pad(parsed.getDate())}`,
            time: `${pad(parsed.getHours())}:${pad(parsed.getMinutes())}`,
        };
    }

    // Local date + time inputs -> UTC ISO-8601 with Z.
    function readDeadline(dateValue, timeValue) {
        if (!dateValue || !timeValue) {
            return null;
        }

        const parts = dateValue.split("-").map(Number);
        const clock = timeValue.split(":").map(Number);

        if (parts.length !== 3 || clock.length !== 2 || parts.some(Number.isNaN) || clock.some(Number.isNaN)) {
            return null;
        }

        const local = new Date(parts[0], parts[1] - 1, parts[2], clock[0], clock[1], 0, 0);

        return Number.isNaN(local.getTime()) ? null : local;
    }

    function toUtcIso(date) {
        return date.toISOString().replace(/\.\d{3}Z$/, "Z");
    }

    function describeError(error) {
        if (!error || typeof error !== "object") {
            return "Something went wrong. Please try again.";
        }

        if (typeof error.description === "string" && error.description !== "") {
            return error.description;
        }

        return "Something went wrong. Please try again.";
    }

    function ensureRoot() {
        let root = document.getElementById(ROOT_ID);

        if (!root) {
            root = make("div");
            root.id = ROOT_ID;
            document.body.append(root);
        }

        return root;
    }

    // --- Dialog --------------------------------------------------------

    function close() {
        if (!activeDialog) {
            return;
        }

        const dialog = activeDialog;
        activeDialog = null;

        document.removeEventListener("keydown", dialog.onKeyDown);
        dialog.root.hidden = true;
        dialog.root.replaceChildren();

        if (dialog.lastFocused && typeof dialog.lastFocused.focus === "function") {
            dialog.lastFocused.focus();
        }
    }

    function open(config) {
        close();

        const options = config || {};
        const mode = options.mode === "edit" ? "edit" : "add";
        const isEdit = mode === "edit";
        const assignment = isEdit ? options.assignment || null : null;

        if (!options.enrolledSubjectId && !(assignment && assignment.enrolledSubjectId)) {
            return;
        }

        const enrolledSubjectId =
            options.enrolledSubjectId ||
            (assignment && assignment.enrolledSubjectId) ||
            0;

        const subjectName = typeof options.subjectName === "string" ? options.subjectName : "";

        const state = {
            mode,
            enrolledSubjectId,
            assignment,
            existingFiles: [],
            pendingFiles: [],
            submissionType: (assignment && assignment.submissionType) || "File",
            busy: false,
        };

        if (isEdit && assignment && Array.isArray(assignment.attachments)) {
            state.existingFiles = assignment.attachments.map((file) => ({
                fileId: file.fileId,
                fileName: file.fileName,
                sizeInBytes: file.sizeInBytes,
                removed: false,
            }));
        }

        const root = ensureRoot();
        const overlay = make("div", "assignment-modal-overlay");
        const dialog = make("article", "assignment-modal");
        dialog.setAttribute("role", "dialog");
        dialog.setAttribute("aria-modal", "true");
        dialog.setAttribute("aria-labelledby", "assignmentModalTitle");

        // Header
        const header = make("header", "assignment-modal-header");
        const title = make("h2", "assignment-modal-title", isEdit ? "Edit assignment" : "Add assignment");
        title.id = "assignmentModalTitle";
        header.append(title);

        if (subjectName !== "") {
            header.append(make("p", "assignment-modal-subject", subjectName));
        }

        // Error banner
        const errorBanner = make("p", "assignment-modal-error");
        errorBanner.setAttribute("role", "alert");
        errorBanner.hidden = true;

        // Title field
        const titleField = make("div", "assignment-modal-field");
        const titleLabel = make("label", "assignment-modal-label", "Title");
        titleLabel.htmlFor = "assignmentModalName";
        const nameInput = make("input", "assignment-modal-input");
        nameInput.id = "assignmentModalName";
        nameInput.type = "text";
        nameInput.maxLength = MAX_NAME_LENGTH;
        nameInput.placeholder = "e.g. Assignment 6";
        nameInput.autocomplete = "off";

        if (isEdit && assignment) {
            nameInput.value = assignment.name || "";
            nameInput.readOnly = true;
            nameInput.classList.add("assignment-modal-input--readonly");
            nameInput.setAttribute("aria-readonly", "true");
        }

        const nameError = make("p", "assignment-modal-field-error");
        nameError.hidden = true;
        titleField.append(titleLabel, nameInput, nameError);

        // Description field
        const descriptionField = make("div", "assignment-modal-field");
        const descriptionLabel = make("label", "assignment-modal-label", "Description");
        descriptionLabel.htmlFor = "assignmentModalDescription";
        const descriptionInput = make("textarea", "assignment-modal-textarea");
        descriptionInput.id = "assignmentModalDescription";
        descriptionInput.maxLength = MAX_DESCRIPTION_LENGTH;
        descriptionInput.placeholder = "Describe what students need to do.";
        descriptionInput.value = (assignment && assignment.description) || "";
        const descriptionError = make("p", "assignment-modal-field-error");
        descriptionError.hidden = true;
        descriptionField.append(descriptionLabel, descriptionInput, descriptionError);

        // Attachment field
        const attachmentField = make("div", "assignment-modal-field");
        attachmentField.append(make("span", "assignment-modal-label", "Attachment"));

        const fileInput = make("input");
        fileInput.type = "file";
        fileInput.multiple = true;
        fileInput.hidden = true;
        fileInput.accept = ALLOWED_EXTENSIONS.map((extension) => `.${extension}`).join(",");

        const dropzone = make("button", "assignment-modal-dropzone");
        dropzone.type = "button";
        dropzone.setAttribute("aria-label", "Attach a file");

        const dropzoneIconLight = make("img", "assignment-modal-dropzone-icon assignment-modal-dropzone-icon--light");
        dropzoneIconLight.src = "./Images/doctor/assignments/assignment-attach-light.svg";
        dropzoneIconLight.alt = "";
        dropzoneIconLight.width = 24;
        dropzoneIconLight.height = 24;

        const dropzoneIconDark = make("img", "assignment-modal-dropzone-icon assignment-modal-dropzone-icon--dark");
        dropzoneIconDark.src = "./Images/doctor/assignments/assignment-attach-dark.svg";
        dropzoneIconDark.alt = "";
        dropzoneIconDark.width = 24;
        dropzoneIconDark.height = 24;

        dropzone.append(
            dropzoneIconLight,
            dropzoneIconDark,
            make("span", "assignment-modal-dropzone-title", "Attach file"),
            make(
                "span",
                "assignment-modal-dropzone-hint",
                "Images, PDF, DOCX, XLSX, PPTX, TXT or ZIP · up to 25 MB each · 10 files max",
            ),
        );

        const fileList = make("div", "assignment-modal-files");
        const attachmentError = make("p", "assignment-modal-field-error");
        attachmentError.hidden = true;

        attachmentField.append(dropzone, fileInput, fileList, attachmentError);

        // Submission type
        const typeField = make("div", "assignment-modal-field");
        typeField.append(make("span", "assignment-modal-label", "Submission type"));
        const chips = make("div", "assignment-modal-chips");
        const chipButtons = SUBMISSION_TYPES.map((type) => {
            const button = make("button", "assignment-modal-chip", type.label);
            button.type = "button";
            button.dataset.value = type.value;
            button.setAttribute("aria-pressed", String(state.submissionType === type.value));
            button.addEventListener("click", () => {
                state.submissionType = type.value;
                chipButtons.forEach((chip) => {
                    chip.setAttribute("aria-pressed", String(chip.dataset.value === type.value));
                });
            });
            chips.append(button);

            return button;
        });
        typeField.append(chips);

        // Grade and deadline
        const gradeDeadlineRow = make("div", "assignment-modal-row");

        const gradeField = make("div", "assignment-modal-field");
        const gradeLabel = make("label", "assignment-modal-label", "Max grade");
        gradeLabel.htmlFor = "assignmentModalMaxGrade";
        const gradeInput = make("input", "assignment-modal-input");
        gradeInput.id = "assignmentModalMaxGrade";
        gradeInput.type = "text";
        gradeInput.inputMode = "decimal";
        gradeInput.placeholder = "e.g. 20";
        gradeInput.autocomplete = "off";
        gradeInput.value =
            isEdit && assignment && typeof assignment.maxGrade === "number" ? String(assignment.maxGrade) : "";
        const gradeError = make("p", "assignment-modal-field-error");
        gradeError.hidden = true;
        gradeField.append(gradeLabel, gradeInput, gradeError);

        const deadline = splitDeadline(isEdit && assignment ? assignment.deadlineUtc : "");

        const dateField = make("div", "assignment-modal-field");
        const dateLabel = make("label", "assignment-modal-label", "Deadline date");
        dateLabel.htmlFor = "assignmentModalDeadlineDate";
        const dateInput = make("input", "assignment-modal-input");
        dateInput.id = "assignmentModalDeadlineDate";
        dateInput.type = "date";
        dateInput.value = deadline.date;
        dateField.append(dateLabel, dateInput);

        const timeField = make("div", "assignment-modal-field");
        const timeLabel = make("label", "assignment-modal-label", "Time");
        timeLabel.htmlFor = "assignmentModalDeadlineTime";
        const timeInput = make("input", "assignment-modal-input");
        timeInput.id = "assignmentModalDeadlineTime";
        timeInput.type = "time";
        timeInput.value = deadline.time;
        timeField.append(timeLabel, timeInput);

        gradeDeadlineRow.append(gradeField, dateField, timeField);

        const deadlineError = make("p", "assignment-modal-field-error");
        deadlineError.hidden = true;

        // Footer
        const footer = make("footer", "assignment-modal-footer");
        const cancelButton = make("button", "assignment-modal-button", "Cancel");
        cancelButton.type = "button";
        const primaryButton = make(
            "button",
            "assignment-modal-button assignment-modal-button--primary",
            isEdit ? "Save changes" : "Add assignment",
        );
        primaryButton.type = "button";
        footer.append(cancelButton, primaryButton);

        dialog.append(
            header,
            errorBanner,
            titleField,
            descriptionField,
            attachmentField,
            typeField,
            gradeDeadlineRow,
            deadlineError,
            footer,
        );
        overlay.append(dialog);
        root.replaceChildren(overlay);
        root.hidden = false;

        // --- File list rendering --------------------------------------

        function totalAttachments() {
            return (
                state.existingFiles.filter((file) => !file.removed).length + state.pendingFiles.length
            );
        }

        function renderFiles() {
            fileList.replaceChildren();

            state.existingFiles
                .filter((file) => !file.removed)
                .forEach((file) => {
                    const row = make("div", "assignment-modal-file");
                    const extension = extensionOf(file.fileName);
                    row.append(
                        make(
                            "span",
                            "assignment-modal-file-chip",
                            extension === "" ? "FILE" : extension.toUpperCase(),
                        ),
                    );

                    const text = make("div", "assignment-modal-file-text");
                    text.append(
                        make("span", "assignment-modal-file-name", file.fileName),
                        make(
                            "span",
                            "assignment-modal-file-meta",
                            `${extension.toUpperCase()} · ${formatSize(file.sizeInBytes)}`,
                        ),
                    );

                    const actions = make("div", "assignment-modal-file-actions");
                    const replace = make("button", "assignment-modal-link", "Replace");
                    replace.type = "button";
                    replace.addEventListener("click", () => {
                        fileInput.dataset.replaceFileId = String(file.fileId);
                        fileInput.multiple = false;
                        fileInput.click();
                    });

                    const remove = make("button", "assignment-modal-link assignment-modal-link--danger", "Remove");
                    remove.type = "button";
                    remove.addEventListener("click", () => {
                        window.confirmModal.show({
                            title: "Remove file?",
                            message: "Are you sure you want to remove \"" + file.fileName + "\"? This will be saved when you click Save.",
                            confirmText: "Remove",
                            cancelText: "Cancel",
                            variant: "danger"
                        }).then(function (confirmed) {
                            if (confirmed) {
                                file.removed = true;
                                hiddenAttachmentError();
                                renderFiles();
                            }
                        });
                    });

                    actions.append(replace, remove);
                    row.append(text, actions);
                    fileList.append(row);
                });

            state.pendingFiles.forEach((file, index) => {
                const row = make("div", "assignment-modal-file");
                const extension = extensionOf(file.name);
                row.append(
                    make(
                        "span",
                        "assignment-modal-file-chip",
                        extension === "" ? "FILE" : extension.toUpperCase(),
                    ),
                );

                const text = make("div", "assignment-modal-file-text");
                text.append(
                    make("span", "assignment-modal-file-name", file.name),
                    make("span", "assignment-modal-file-meta", `Ready to upload · ${formatSize(file.size)}`),
                );

                const actions = make("div", "assignment-modal-file-actions");
                const remove = make("button", "assignment-modal-link assignment-modal-link--danger", "Remove");
                remove.type = "button";
                remove.addEventListener("click", () => {
                    window.confirmModal.show({
                        title: "Remove file?",
                        message: "Are you sure you want to remove \"" + file.name + "\"?",
                        confirmText: "Remove",
                        cancelText: "Cancel",
                        variant: "danger"
                    }).then(function (confirmed) {
                        if (confirmed) {
                            state.pendingFiles.splice(index, 1);
                            hiddenAttachmentError();
                            renderFiles();
                        }
                    });
                });

                actions.append(remove);
                row.append(text, actions);
                fileList.append(row);
            });
        }

        function showAttachmentError(message) {
            attachmentError.textContent = message;
            attachmentError.hidden = false;
        }

        function hiddenAttachmentError() {
            attachmentError.hidden = true;
            attachmentError.textContent = "";
        }

        function addFiles(fileListLike, replaceFileId) {
            const incoming = Array.from(fileListLike || []);

            if (incoming.length === 0) {
                return;
            }

            hiddenAttachmentError();

            const target = state.existingFiles.find((file) => String(file.fileId) === String(replaceFileId));
            const slots = MAX_FILES - (totalAttachments() - (target ? 1 : 0));
            const accepted = [];

            for (const file of incoming) {
                if (accepted.length >= slots) {
                    showAttachmentError(`An assignment can hold at most ${MAX_FILES} files.`);
                    break;
                }

                const extension = extensionOf(file.name);

                if (!ALLOWED_EXTENSIONS.includes(extension)) {
                    showAttachmentError(`"${file.name}" is not an allowed file type.`);
                    continue;
                }

                if (file.size > MAX_FILE_BYTES) {
                    showAttachmentError(`"${file.name}" is larger than 25 MB.`);
                    continue;
                }

                accepted.push(file);
            }

            if (accepted.length === 0) {
                renderFiles();
                return;
            }

            if (target) {
                target.removed = true;
            }

            state.pendingFiles.push(...(replaceFileId ? accepted.slice(0, 1) : accepted));
            renderFiles();
        }

        // --- Validation ----------------------------------------------

        function clearError(input, errorNode) {
            errorNode.hidden = true;
            errorNode.textContent = "";

            if (input) {
                input.removeAttribute("aria-invalid");
            }
        }

        function showFieldError(input, errorNode, message) {
            errorNode.textContent = message;
            errorNode.hidden = false;

            if (input) {
                input.setAttribute("aria-invalid", "true");
            }
        }

        function validateName() {
            clearError(nameInput, nameError);

            if (isEdit) {
                return true;
            }

            const value = nameInput.value.trim();

            if (value === "") {
                showFieldError(nameInput, nameError, "Enter an assignment title.");
                return false;
            }

            if (value.length > MAX_NAME_LENGTH) {
                showFieldError(nameInput, nameError, `Use at most ${MAX_NAME_LENGTH} characters.`);
                return false;
            }

            return true;
        }

        function validateDescription() {
            clearError(descriptionInput, descriptionError);

            if (descriptionInput.value.trim().length > MAX_DESCRIPTION_LENGTH) {
                showFieldError(
                    descriptionInput,
                    descriptionError,
                    `Use at most ${MAX_DESCRIPTION_LENGTH} characters.`,
                );
                return false;
            }

            return true;
        }

        function validateGrade() {
            clearError(gradeInput, gradeError);

            const value = gradeInput.value.trim().replace(",", ".");

            if (value === "") {
                showFieldError(gradeInput, gradeError, "Enter the maximum grade.");
                return false;
            }

            if (!/^\d+(\.\d{1,2})?$/.test(value)) {
                showFieldError(gradeInput, gradeError, "Use a number with at most two decimals.");
                return false;
            }

            const parsed = Number(value);

            if (!(parsed > 0) || parsed > 999.99) {
                showFieldError(gradeInput, gradeError, "The maximum grade must be between 0 and 999.99.");
                return false;
            }

            return true;
        }

        function validateDeadline() {
            clearError(dateInput, deadlineError);
            clearError(timeInput, deadlineError);
            deadlineError.hidden = true;

            const parsed = readDeadline(dateInput.value, timeInput.value);

            if (!parsed) {
                showFieldError(dateInput, deadlineError, "Choose a deadline date and time.");
                return null;
            }

            if (parsed.getTime() <= Date.now()) {
                showFieldError(dateInput, deadlineError, "The deadline must be in the future.");
                return null;
            }

            if (isEdit && assignment && typeof assignment.deadlineUtc === "string") {
                const stored = new Date(assignment.deadlineUtc);

                if (!Number.isNaN(stored.getTime()) && parsed.getTime() < stored.getTime()) {
                    showFieldError(
                        dateInput,
                        deadlineError,
                        "The deadline cannot be earlier than the current deadline.",
                    );
                    return null;
                }
            }

            return parsed;
        }

        function setBusy(busy, label) {
            state.busy = busy;
            nameInput.disabled = busy;
            descriptionInput.disabled = busy;
            gradeInput.disabled = busy;
            dateInput.disabled = busy;
            timeInput.disabled = busy;
            dropzone.disabled = busy;
            chipButtons.forEach((chip) => {
                chip.disabled = busy;
            });
            cancelButton.disabled = busy;
            primaryButton.disabled = busy;
            primaryButton.textContent = busy
                ? label || "Saving..."
                : isEdit
                  ? "Save changes"
                  : "Add assignment";
        }

        function showError(message) {
            errorBanner.textContent = message;
            errorBanner.hidden = false;
        }

        function clearBanner() {
            errorBanner.hidden = true;
            errorBanner.textContent = "";
        }

        // --- Submit ---------------------------------------------------

        async function submit() {
            if (state.busy) {
                return;
            }

            clearBanner();

            const nameOk = validateName();
            const descriptionOk = validateDescription();
            const gradeOk = validateGrade();
            const deadlineDate = validateDeadline();

            if (!nameOk || !descriptionOk || !gradeOk || !deadlineDate) {
                const firstInvalid = dialog.querySelector('[aria-invalid="true"]');

                if (firstInvalid) {
                    firstInvalid.focus();
                }

                return;
            }

            const description = descriptionInput.value.trim();
            const maxGrade = Number(gradeInput.value.trim().replace(",", "."));
            const deadlineUtc = toUtcIso(deadlineDate);

            setBusy(true);

            try {
                if (isEdit) {
                    // First, save the assignment (description, type, grade, deadline)
                    // Only upload new files AFTER the edit succeeds to avoid duplicates on validation failure
                    setBusy(true, "Saving...");

                    const updated = await doctorApi.editAssignment(assignment.id, {
                        description: description === "" ? null : description,
                        submissionType: state.submissionType,
                        maxGrade,
                        deadlineUtc,
                    });

                    // Now handle file operations
                    const removed = state.existingFiles.filter((file) => file.removed);

                    for (const file of removed) {
                        await doctorApi.removeFileFromAssignment(assignment.id, file.fileId);
                    }

                    if (state.pendingFiles.length > 0) {
                        setBusy(true, "Uploading...");

                        for (const file of state.pendingFiles) {
                            await doctorApi.addFileToAssignment(assignment.id, file);
                        }
                    }

                    close();

                    if (typeof options.onSaved === "function") {
                        options.onSaved({ mode, assignment: updated });
                    }

                    return;
                }

                let uploadId = null;

                if (state.pendingFiles.length > 0) {
                    uploadId = makeUploadId();

                    for (let index = 0; index < state.pendingFiles.length; index += 1) {
                        setBusy(true, `Uploading ${index + 1} of ${state.pendingFiles.length}...`);
                        await doctorApi.uploadFile(uploadId, enrolledSubjectId, state.pendingFiles[index]);
                    }
                }

                setBusy(true, "Saving...");

                const created = await doctorApi.createAssignment({
                    enrolledSubjectId,
                    uploadId,
                    name: nameInput.value.trim(),
                    description: description === "" ? null : description,
                    submissionType: state.submissionType,
                    maxGrade,
                    deadlineUtc,
                });

                close();

                if (typeof options.onSaved === "function") {
                    options.onSaved({ mode, assignment: created });
                }
            } catch (error) {
                setBusy(false);

                if (error && error.errorCode === "DuplicateAssignmentName") {
                    showFieldError(
                        nameInput,
                        nameError,
                        "An assignment with this name already exists in this subject.",
                    );
                }

                showError(describeError(error));

                if (error && (error.status === 401 || error.status === 403)) {
                    primaryButton.disabled = true;
                }
            }
        }

        // --- Wiring ---------------------------------------------------

        dropzone.addEventListener("click", () => {
            delete fileInput.dataset.replaceFileId;
            fileInput.multiple = true;
            fileInput.click();
        });

        fileInput.addEventListener("change", () => {
            const replaceFileId = fileInput.dataset.replaceFileId;
            addFiles(fileInput.files, replaceFileId);
            fileInput.value = "";
            delete fileInput.dataset.replaceFileId;
            fileInput.multiple = true;
        });

        nameInput.addEventListener("input", () => clearError(nameInput, nameError));
        descriptionInput.addEventListener("input", () => clearError(descriptionInput, descriptionError));
        gradeInput.addEventListener("input", () => clearError(gradeInput, gradeError));
        dateInput.addEventListener("input", () => {
            deadlineError.hidden = true;
            clearError(dateInput, deadlineError);
        });
        timeInput.addEventListener("input", () => {
            deadlineError.hidden = true;
            clearError(timeInput, deadlineError);
        });

        cancelButton.addEventListener("click", close);
        primaryButton.addEventListener("click", submit);

        overlay.addEventListener("mousedown", (event) => {
            if (event.target === overlay && !state.busy) {
                close();
            }
        });

        dialog.addEventListener("keydown", (event) => {
            if (event.key !== "Enter") {
                return;
            }

            if (event.target.tagName === "TEXTAREA" || event.target.tagName === "BUTTON") {
                return;
            }

            event.preventDefault();
            submit();
        });

        const onKeyDown = (event) => {
            if (event.key === "Escape" && !state.busy) {
                close();
            }
        };

        document.addEventListener("keydown", onKeyDown);

        activeDialog = {
            root,
            lastFocused: document.activeElement,
            onKeyDown,
        };

        renderFiles();

        if (isEdit) {
            descriptionInput.focus();
        } else {
            nameInput.focus();
        }
    }

    window.assignmentModal = {
        openAdd(config) {
            open({ ...(config || {}), mode: "add" });
        },
        openEdit(config) {
            open({ ...(config || {}), mode: "edit" });
        },
        close,
    };
})();
