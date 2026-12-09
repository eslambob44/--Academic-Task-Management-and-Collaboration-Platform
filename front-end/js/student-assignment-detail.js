// Student assignment detail page. All backend calls go through studentApi.

(function () {
  "use strict";

  const params = new URLSearchParams(window.location.search);
  const assignmentId = Number(params.get("assignment"));

  const detailHeader = document.getElementById("detailHeader");
  const detailCards = document.getElementById("detailCards");
  const infoCards = document.getElementById("infoCards");
  const assignmentTitle = document.getElementById("assignmentTitle");
  const assignmentMeta = document.getElementById("assignmentMeta");
  const assignmentStatus = document.getElementById("assignmentStatus");
  const submitButton = document.getElementById("submitButton");
  const descriptionContent = document.getElementById("descriptionContent");
  const attachmentsArea = document.getElementById("attachmentsArea");
  const deadlineValue = document.getElementById("deadlineValue");
  const submissionTypeValue = document.getElementById("submissionTypeValue");
  const maxGradeValue = document.getElementById("maxGradeValue");
  const submissionSection = document.getElementById("submissionSection");
  const submissionCard = document.getElementById("submissionCard");
  const submissionFiles = document.getElementById("submissionFiles");
  const gradeCard = document.getElementById("gradeCard");
  const gradeValue = document.getElementById("gradeValue");
  const feedbackCard = document.getElementById("feedbackCard");
  const feedbackContent = document.getElementById("feedbackContent");
  const gradedRow = document.getElementById("gradedRow");
  const gradeSubmissionCard = document.getElementById("gradeSubmissionCard");
  const gradeSubmissionFiles = document.getElementById("gradeSubmissionFiles");
  const detailNotice = document.getElementById("detailNotice");

  let assignment = null;
  let submissionState = null;
  let enrolledSubjectId = 0;
  let subjectName = "Subject";
  let createdBy = "";
  let uploadId = null;

  function make(tag, className, text) {
    const element = document.createElement(tag);
    if (className) {
      element.className = className;
    }
    if (text !== undefined && text !== null) {
      element.textContent = String(text);
    }
    return element;
  }

  function makeIconPair(prefix, lightSrc, darkSrc, size) {
    const light = make("img", prefix + " " + prefix + "--light");
    light.src = lightSrc;
    light.alt = "";
    light.width = size;
    light.height = size;

    const dark = make("img", prefix + " " + prefix + "--dark");
    dark.src = darkSrc;
    dark.alt = "";
    dark.width = size;
    dark.height = size;

    return [light, dark];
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

  function showNotice(message, isInfo = false) {
    detailNotice.textContent = message || "";
    detailNotice.hidden = !message;
    if (isInfo) {
      detailNotice.classList.add("student-assignment-detail-notice--info");
    } else {
      detailNotice.classList.remove("student-assignment-detail-notice--info");
    }
  }

  function showBusy(busy) {
    detailNotice.setAttribute("aria-busy", String(busy));
  }

  function parseUtc(isoValue) {
    if (!isoValue) return new Date(NaN);
    const s = String(isoValue).trim();
    return new Date(s.endsWith("Z") ? s : s + "Z");
  }

  function formatDateTime(isoValue) {
    const date = parseUtc(isoValue);

    if (Number.isNaN(date.getTime())) {
      return "\u2014";
    }

    const day = date.toLocaleDateString("en-US", {
      month: "short",
      day: "numeric",
      year: "numeric",
    });
    const time = date.toLocaleTimeString("en-US", {
      hour: "numeric",
      minute: "2-digit",
    });

    return day + ", " + time;
  }

  function getRelativeDeadline(deadlineUtc) {
    const deadline = parseUtc(deadlineUtc);
    const now = new Date();

    if (Number.isNaN(deadline.getTime())) {
      return "";
    }

    const diffMs = deadline.getTime() - now.getTime();
    const diffDays = Math.ceil(diffMs / (1000 * 60 * 60 * 24));

    if (diffDays < 0) {
      return "Deadline passed";
    }
    if (diffDays === 0) {
      return "Due today";
    }
    if (diffDays === 1) {
      return "1 day left";
    }
    return diffDays + " days left";
  }

  function submissionTypeLabel(type) {
    return type === "Image" ? "Images" : "File";
  }

  function fileExtension(fileName) {
    const parts = String(fileName || "").split(".");
    return parts.length > 1 ? parts[parts.length - 1].toUpperCase() : "FILE";
  }

  function getFileMimeCategory(fileName) {
    const ext = fileExtension(fileName).toLowerCase();
    if (ext === "pdf") return "pdf";
    if (
      ["jpg", "jpeg", "png", "gif", "webp", "svg", "bmp", "ico"].includes(ext)
    )
      return "image";
    return "unknown";
  }

  function statusChipClass(status) {
    switch (status) {
      case "To do":
        return "student-assignment-detail-status-chip--todo";
      case "Submitted":
        return "student-assignment-detail-status-chip--submitted";
      case "Graded":
        return "student-assignment-detail-status-chip--graded";
      default:
        return "student-assignment-detail-status-chip--todo";
    }
  }

  // --- Header ----------------------------------------------------------

  function renderAssignment() {
    assignmentTitle.textContent = assignment.assignmentName;
    document.title = assignment.assignmentName + " | UniTask Student";

    // Determine status
    let status = "To do";
    if (submissionState && submissionState.submissionId) {
      if (
        submissionState.grade !== null &&
        submissionState.grade !== undefined
      ) {
        status = "Graded";
      } else {
        status = "Submitted";
      }
    }

    // Header meta: status chip next to the title, subject · doctor below it.
    const metaParts = [];
    if (subjectName) {
      metaParts.push(subjectName);
    }
    if (createdBy) {
      metaParts.push(createdBy);
    }

    assignmentStatus.hidden = false;
    assignmentStatus.className =
      "student-assignment-detail-status-chip " + statusChipClass(status);
    assignmentStatus.textContent = status;
    assignmentMeta.textContent = metaParts.join(" \u00b7 ");

    const description =
      typeof assignment.description === "string"
        ? assignment.description.trim()
        : "";

    if (description === "") {
      descriptionContent.textContent = "No description.";
      descriptionContent.classList.add(
        "student-assignment-detail-description--muted",
      );
    } else {
      descriptionContent.textContent = description;
      descriptionContent.classList.remove(
        "student-assignment-detail-description--muted",
      );
    }

    renderAttachments();
    renderInfoCards();
    renderSubmissionSection(status);

    // Submit button logic
    const deadline = parseUtc(assignment.deadlineUtc);
    const now = new Date();
    const isOverdue =
      !Number.isNaN(deadline.getTime()) && deadline.getTime() <= now.getTime();

    if (status === "To do") {
      submitButton.hidden = false;
      submitButton.disabled = isOverdue;
    } else {
      submitButton.hidden = true;
    }
  }

  function renderAttachments() {
    const files = Array.isArray(assignment.attachments)
      ? assignment.attachments
      : [];

    attachmentsArea.replaceChildren();
    attachmentsArea.hidden = files.length === 0;

    files.forEach((file) => {
      const row = make("div", "student-assignment-detail-attachment-row");
      // Filename only, no extension chip
      const nameButton = make(
        "button",
        "student-assignment-detail-attachment-name",
        file.fileName,
      );
      nameButton.type = "button";
      nameButton.addEventListener("click", () =>
        handleFileAction(file, "view", true),
      );

      row.append(nameButton);
      attachmentsArea.append(row);
    });
  }

  function renderInfoCards() {
    // DEADLINE card: date on line 1; the relative label only while the
    // assignment is still to do (the design drops it once submitted/graded).
    const deadlineDate = formatDateTime(assignment.deadlineUtc);
    const isSubmitted = !!(submissionState && submissionState.submissionId);
    const deadlineRelative = isSubmitted
      ? ""
      : getRelativeDeadline(assignment.deadlineUtc);
    deadlineValue.innerHTML =
      deadlineDate +
      (deadlineRelative
        ? '<br><span class="student-assignment-detail-deadline-relative">' +
          deadlineRelative +
          "</span>"
        : "");

    submissionTypeValue.textContent = submissionTypeLabel(
      assignment.submissionType,
    );
    maxGradeValue.textContent = assignment.maxGrade.toString();
  }

  function renderSubmissionSection(status) {
    // Hide all first
    submissionCard.hidden = true;
    gradedRow.hidden = true;
    gradeCard.hidden = true;
    feedbackCard.hidden = true;
    gradeSubmissionCard.hidden = true;

    // The graded view replaces the info row with the grade and feedback cards.
    infoCards.hidden = status === "Graded";

    if (status === "Submitted") {
      submissionCard.hidden = false;
      renderSubmissionFiles(submissionFiles, submissionState.files || []);
    } else if (status === "Graded") {
      // GRADE and FEEDBACK as two side-by-side cards
      gradedRow.hidden = false;
      gradeCard.hidden = false;
      gradeValue.replaceChildren(
        make(
          "span",
          "student-assignment-detail-grade-score",
          String(submissionState.grade),
        ),
        make(
          "span",
          "student-assignment-detail-grade-max",
          "/ " + assignment.maxGrade,
        ),
      );

      feedbackCard.hidden = false;
      feedbackContent.textContent =
        submissionState.feedback || "No feedback provided.";

      // SUBMITTED FILE as separate full-width card
      gradeSubmissionCard.hidden = false;
      renderSubmissionFiles(gradeSubmissionFiles, submissionState.files || []);
    }
  }

  function renderSubmissionFiles(container, files) {
    container.replaceChildren();

    files.forEach((file) => {
      const row = make("div", "student-assignment-detail-submission-file-row");
      // Filename as button (styled like attachment link)
      const nameButton = make(
        "button",
        "student-assignment-detail-submission-file-name",
        file.fileName,
      );
      nameButton.type = "button";
      nameButton.addEventListener("click", () => downloadSubmissionFile(file));

      // Grey size text
      const sizeText = make(
        "span",
        "student-assignment-detail-submission-file-size",
        formatSize(file.sizeInBytes),
      );

      row.append(nameButton, sizeText);
      container.append(row);
    });
  }

  // --- File handling ---------------------------------------------------

  function handleFileAction(file, action, isAttachment) {
    if (action === "view") {
      if (isAttachment) {
        if (enrolledSubjectId <= 0) {
          showNotice("Cannot open attachment: enrolled subject not available.");
          return;
        }

        const filename = file.fileName;
        const category = getFileMimeCategory(filename);
        const mimeType =
          category === "pdf"
            ? "application/pdf"
            : category === "image"
              ? "image/*"
              : "";

        // For non-viewable types, just download directly
        if (category !== "pdf" && category !== "image") {
          studentApi
            .downloadAssignmentFile(enrolledSubjectId, file.fileId)
            .then((result) => {
              const url = URL.createObjectURL(result.blob);
              const downloadFilename = result.filename || filename;
              const link = document.createElement("a");
              link.href = url;
              link.download = downloadFilename;
              document.body.append(link);
              link.click();
              link.remove();
              URL.revokeObjectURL(url);
            })
            .catch((error) => {
              showNotice(
                (error && error.description) || "The file could not be opened.",
              );
            });
          return;
        }

        // For viewable types (PDF/image), show loading modal first
        if (window.fileViewerModal) {
          window.fileViewerModal.show({
            filename: filename,
            mimeType: mimeType,
            loading: true,
          });
        }

        studentApi
          .downloadAssignmentFile(enrolledSubjectId, file.fileId)
          .then((result) => {
            const url = URL.createObjectURL(result.blob);
            const downloadFilename = result.filename || filename;

            if (window.fileViewerModal) {
              window.fileViewerModal
                .setContent({
                  url: url,
                  filename: downloadFilename,
                  mimeType: mimeType,
                  blob: result.blob,
                })
                .finally(function () {
                  URL.revokeObjectURL(url);
                });
            } else {
              // Fallback: open in new tab
              window.open(url, "_blank");
              setTimeout(() => URL.revokeObjectURL(url), 1000);
            }
          })
          .catch((error) => {
            if (window.fileViewerModal) {
              window.fileViewerModal.hide();
            }
            showNotice(
              (error && error.description) || "The file could not be opened.",
            );
          });
      }
    }
  }

  function downloadSubmissionFile(file) {
    if (!submissionState || !submissionState.submissionId) {
      return;
    }

    const filename = file.fileName;
    const category = getFileMimeCategory(filename);
    const mimeType =
      category === "pdf"
        ? "application/pdf"
        : category === "image"
          ? "image/*"
          : "";

    // For non-viewable types, just download directly
    if (category !== "pdf" && category !== "image") {
      studentApi
        .downloadSubmissionFile(submissionState.submissionId, file.fileId)
        .then((result) => {
          const url = URL.createObjectURL(result.blob);
          const downloadFilename = result.filename || filename;
          const link = document.createElement("a");
          link.href = url;
          link.download = downloadFilename;
          document.body.append(link);
          link.click();
          link.remove();
          URL.revokeObjectURL(url);
        })
        .catch((error) => {
          showNotice(
            (error && error.description) || "The file could not be downloaded.",
          );
        });
      return;
    }

    // For viewable types (PDF/image), show loading modal first
    if (window.fileViewerModal) {
      window.fileViewerModal.show({
        filename: filename,
        mimeType: mimeType,
        loading: true,
      });
    }

    studentApi
      .downloadSubmissionFile(submissionState.submissionId, file.fileId)
      .then((result) => {
        const url = URL.createObjectURL(result.blob);
        const downloadFilename = result.filename || filename;

        if (window.fileViewerModal) {
          window.fileViewerModal
            .setContent({
              url: url,
              filename: downloadFilename,
              mimeType: mimeType,
              blob: result.blob,
            })
            .finally(function () {
              URL.revokeObjectURL(url);
            });
        } else {
          // Fallback: open in new tab
          window.open(url, "_blank");
          setTimeout(() => URL.revokeObjectURL(url), 1000);
        }
      })
      .catch((error) => {
        if (window.fileViewerModal) {
          window.fileViewerModal.hide();
        }
        showNotice(
          (error && error.description) || "The file could not be downloaded.",
        );
      });
  }

  // --- Custom Submit Modal ---------------------------------------------

  const SUBMIT_MODAL_ROOT_ID = "studentSubmitModalRoot";
  let submitModalDialog = null;

  function closeSubmitModal() {
    if (!submitModalDialog) {
      return;
    }

    document.removeEventListener("keydown", submitModalDialog.onKeyDown);
    submitModalDialog.root.hidden = true;
    submitModalDialog.root.replaceChildren();

    // Restore focus to submit button
    if (submitButton && typeof submitButton.focus === "function") {
      submitButton.focus();
    }

    submitModalDialog = null;

    uploadId = null;
  }

  function ensureSubmitModalRoot() {
    let root = document.getElementById(SUBMIT_MODAL_ROOT_ID);
    if (!root) {
      root = make("div");
      root.id = SUBMIT_MODAL_ROOT_ID;
      document.body.append(root);
    }
    return root;
  }

  function openSubmitModal() {
    if (!assignment) {
      return;
    }

    closeSubmitModal();

    uploadId = crypto.randomUUID
      ? crypto.randomUUID()
      : "upload-" + Date.now() + "-" + Math.random().toString(36).substr(2, 9);

    const isImageType = assignment.submissionType === "Image";
    const acceptedTypes = isImageType ? ["image/*"] : [];
    const maxFileSize = 25 * 1024 * 1024; // 25 MB
    const maxFiles = 10;

    const state = {
      pendingFiles: [],
      busy: false,
    };

    const root = ensureSubmitModalRoot();
    const overlay = make("div", "student-submit-modal-overlay");
    const dialog = make("article", "student-submit-modal");
    dialog.setAttribute("role", "dialog");
    dialog.setAttribute("aria-modal", "true");
    dialog.setAttribute("aria-labelledby", "studentSubmitModalTitle");

    // Header
    const header = make("header", "student-submit-modal-header");
    const title = make("h2", "student-submit-modal-title", "Submit assignment");
    title.id = "studentSubmitModalTitle";
    header.append(title);

    // Subtitle: assignment name · Accepted: File/Images
    const acceptedLabel = submissionTypeLabel(assignment.submissionType);
    const subtitle = make(
      "p",
      "student-submit-modal-subtitle",
      assignment.assignmentName + " \u00b7 Accepted: " + acceptedLabel,
    );
    header.append(subtitle);

    // Error banner
    const errorBanner = make("p", "student-submit-modal-error");
    errorBanner.setAttribute("role", "alert");
    errorBanner.hidden = true;

    // File drop zone
    const fileField = make("div", "student-submit-modal-field");

    const fileInput = make("input");
    fileInput.type = "file";
    fileInput.multiple = true;
    fileInput.hidden = true;
    fileInput.accept = acceptedTypes.join(",");

    const dropzone = make("button", "student-submit-modal-dropzone");
    dropzone.type = "button";
    dropzone.setAttribute("aria-label", "Attach files");

    // const dropzoneIconLight = make("img", "student-submit-modal-dropzone-icon student-submit-modal-dropzone-icon--light");
    // dropzoneIconLight.src = "./Images/student/assignments/assignment-attach-light.svg";
    // dropzoneIconLight.alt = "";
    // dropzoneIconLight.width = 24;
    // dropzoneIconLight.height = 24;

    // const dropzoneIconDark = make("img", "student-submit-modal-dropzone-icon student-submit-modal-dropzone-icon--dark");
    // dropzoneIconDark.src = "./Images/student/assignments/assignment-attach-dark.svg";
    // dropzoneIconDark.alt = "";
    // dropzoneIconDark.width = 24;
    // dropzoneIconDark.height = 24;

    // Drop zone title with "browse" as link-styled text; the whole drop zone
    // is the button, so nested focusable markup is avoided.
    const dropzoneTitle = make(
      "span",
      "student-submit-modal-dropzone-title",
      "Drag & drop or ",
    );
    const browseLink = make(
      "span",
      "student-submit-modal-browse-link",
      "browse",
    );
    dropzoneTitle.appendChild(browseLink);
    dropzoneTitle.append(" to add another file");

    // No hint line with extensions/size

    dropzone.append(dropzoneTitle);

    const fileList = make("div", "student-submit-modal-files");
    const fileError = make("p", "student-submit-modal-field-error");
    fileError.hidden = true;

    fileField.append(dropzone, fileInput, fileList, fileError);

    // Footer
    const footer = make("footer", "student-submit-modal-footer");
    const cancelButton = make(
      "button",
      "student-submit-modal-button",
      "Cancel",
    );
    cancelButton.type = "button";
    const submitButtonModal = make(
      "button",
      "student-submit-modal-button student-submit-modal-button--primary",
      "Submit",
    );
    submitButtonModal.type = "button";
    footer.append(cancelButton, submitButtonModal);

    dialog.append(header, errorBanner, fileField, footer);
    overlay.append(dialog);
    root.replaceChildren(overlay);
    root.hidden = false;

    // --- Helpers ------------------------------------------------------

    function extensionOf(fileName) {
      const dot = fileName.lastIndexOf(".");
      return dot < 0 ? "" : fileName.slice(dot + 1).toLowerCase();
    }

    const ALLOWED_EXTENSIONS = [
      "jpg",
      "jpeg",
      "png",
      "gif",
      "webp",
      "svg",
      "bmp",
      "ico",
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

    function totalFiles() {
      return state.pendingFiles.length;
    }

    function renderFileList() {
      fileList.replaceChildren();

      state.pendingFiles.forEach((file, index) => {
        const row = make("div", "student-submit-modal-file");
        // No extension chip

        const text = make("div", "student-submit-modal-file-text");
        text.append(
          make("span", "student-submit-modal-file-name", file.name),
          make(
            "span",
            "student-submit-modal-file-meta",
            `${formatSize(file.size)}`,
          ),
        );

        const actions = make("div", "student-submit-modal-file-actions");
        const remove = make(
          "button",
          "student-submit-modal-link student-submit-modal-link--danger",
          "Remove",
        );
        remove.type = "button";
        remove.addEventListener("click", () => {
          state.pendingFiles.splice(index, 1);
          hideFileError();
          renderFileList();
        });

        actions.append(remove);
        row.append(text, actions);
        fileList.append(row);
      });
    }

    function showFileError(message) {
      fileError.textContent = message;
      fileError.hidden = false;
    }

    function hideFileError() {
      fileError.hidden = true;
      fileError.textContent = "";
    }

    function addFiles(fileListLike, replaceFileId) {
      const incoming = Array.from(fileListLike || []);

      if (incoming.length === 0) {
        return;
      }

      hideFileError();

      const slots = maxFiles - totalFiles();
      const accepted = [];

      for (const file of incoming) {
        if (accepted.length >= slots) {
          showFileError(`You can attach at most ${maxFiles} files.`);
          break;
        }

        const ext = extensionOf(file.name);

        if (isImageType && !file.type.startsWith("image/")) {
          showFileError(
            `"${file.name}" is not an image. Only images are allowed.`,
          );
          continue;
        }

        if (!isImageType && !ALLOWED_EXTENSIONS.includes(ext)) {
          showFileError(`"${file.name}" is not an allowed file type.`);
          continue;
        }

        if (file.size > maxFileSize) {
          showFileError(`"${file.name}" exceeds the 25 MB limit.`);
          continue;
        }

        accepted.push(file);
      }

      if (accepted.length === 0) {
        renderFileList();
        return;
      }

      state.pendingFiles.push(...accepted);
      renderFileList();
    }

    function setBusy(busy, label) {
      state.busy = busy;
      dropzone.disabled = busy;
      fileInput.disabled = busy;
      cancelButton.disabled = busy;
      submitButtonModal.disabled = busy;
      submitButtonModal.textContent = busy
        ? label || "Submitting..."
        : "Submit";
    }

    function showError(message) {
      errorBanner.textContent = message;
      errorBanner.hidden = false;
    }

    function clearError() {
      errorBanner.hidden = true;
      errorBanner.textContent = "";
    }

    // Focus trap elements
    let focusableElements = [];
    let firstFocusable = null;
    let lastFocusable = null;

    function updateFocusableElements() {
      const selector =
        'button:not([disabled]), [href], input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
      focusableElements = Array.from(dialog.querySelectorAll(selector)).filter(
        (element) => !element.hidden && element.getClientRects().length > 0,
      );
      firstFocusable = focusableElements[0];
      lastFocusable = focusableElements[focusableElements.length - 1];
    }

    function handleTabTrap(event) {
      if (event.key !== "Tab") return;

      updateFocusableElements();

      if (event.shiftKey) {
        if (document.activeElement === firstFocusable) {
          event.preventDefault();
          lastFocusable?.focus();
        }
      } else {
        if (document.activeElement === lastFocusable) {
          event.preventDefault();
          firstFocusable?.focus();
        }
      }
    }

    // --- Submit logic --------------------------------------------------

    async function doSubmit() {
      if (state.busy) {
        return;
      }

      clearError();

      if (state.pendingFiles.length === 0) {
        showFileError("At least one file is required.");
        return;
      }

      // Validate file sizes and types again (defensive)
      for (const file of state.pendingFiles) {
        if (file.size > maxFileSize) {
          showFileError(`"${file.name}" exceeds the 25 MB limit.`);
          return;
        }
        if (isImageType && !file.type.startsWith("image/")) {
          showFileError(
            `"${file.name}" is not an image. Only images are allowed.`,
          );
          return;
        }
      }

      setBusy(true, "Uploading...");

      try {
        // Upload each file
        for (let index = 0; index < state.pendingFiles.length; index += 1) {
          const file = state.pendingFiles[index];
          setBusy(
            true,
            `Uploading ${index + 1} of ${state.pendingFiles.length}...`,
          );
          const result = await studentApi.uploadAssignmentFile(
            assignmentId,
            uploadId,
            file,
          );
          if (!result || result.error) {
            throw new Error(
              result?.error?.description || `Upload failed for ${file.name}`,
            );
          }
        }

        setBusy(true, "Submitting...");

        // Submit the assignment
        const submitResult = await studentApi.submitAssignment(
          assignmentId,
          uploadId,
        );
        if (!submitResult || submitResult.error) {
          throw new Error(
            submitResult?.error?.description || "Submission failed",
          );
        }

        closeSubmitModal();

        // Show success overlay
        if (window.assignmentSuccess) {
          window.assignmentSuccess.show({
            title: "Assignment submitted",
            message:
              "Your file was sent to " +
              createdBy +
              ". Returning to the assignment...",
            duration: 2500,
            onDone: () => {
              loadSubmissionState();
            },
          });
        } else {
          loadSubmissionState();
        }
      } catch (error) {
        setBusy(false);
        showError(
          (error && error.message) ||
            (error && error.description) ||
            "Submission failed. Please try again.",
        );
      }
    }

    // --- Wiring --------------------------------------------------------

    dropzone.addEventListener("click", () => {
      fileInput.multiple = true;
      fileInput.click();
    });

    dropzone.addEventListener("dragover", (event) => {
      event.preventDefault();
      dropzone.classList.add("student-submit-modal-dropzone--dragover");
    });

    dropzone.addEventListener("dragleave", () => {
      dropzone.classList.remove("student-submit-modal-dropzone--dragover");
    });

    dropzone.addEventListener("drop", (event) => {
      event.preventDefault();
      dropzone.classList.remove("student-submit-modal-dropzone--dragover");
      addFiles(event.dataTransfer.files);
    });

    fileInput.addEventListener("change", () => {
      addFiles(fileInput.files);
      fileInput.value = "";
    });

    cancelButton.addEventListener("click", closeSubmitModal);
    submitButtonModal.addEventListener("click", doSubmit);

    overlay.addEventListener("mousedown", (event) => {
      if (event.target === overlay && !state.busy) {
        closeSubmitModal();
      }
    });

    const onKeyDown = (event) => {
      if (event.key === "Escape" && !state.busy) {
        closeSubmitModal();
      } else if (event.key === "Tab") {
        handleTabTrap(event);
      }
    };

    document.addEventListener("keydown", onKeyDown);

    submitModalDialog = {
      root,
      onKeyDown,
      lastFocused: document.activeElement,
    };

    // Focus first interactive element
    updateFocusableElements();
    firstFocusable?.focus();
  }

  // --- Loading ---------------------------------------------------------

  function hideDetailForError() {
    detailHeader.hidden = true;
    detailCards.hidden = true;
    submissionSection.hidden = true;
    submitButton.hidden = true;
  }

  function showFatalError(message) {
    hideDetailForError();
    showNotice(message);

    const link = make(
      "a",
      "student-assignment-detail-back-link",
      "Back to assignments",
    );
    link.href = "./student-assignments.html";
    detailNotice.append(document.createElement("br"), link);
  }

  async function load() {
    if (!Number.isInteger(assignmentId) || assignmentId < 1) {
      showFatalError("A valid assignment is required.");
      return;
    }

    try {
      const [assignmentResult, submissionResult] = await Promise.allSettled([
        studentApi.getAssignmentInfo(assignmentId),
        studentApi.getSubmissionState(assignmentId),
      ]);

      if (assignmentResult.status === "fulfilled") {
        assignment = assignmentResult.value;
      } else {
        throw assignmentResult.reason;
      }

      if (submissionResult.status === "fulfilled") {
        submissionState = submissionResult.value;
      } else {
        submissionState = null;
      }

      if (!assignment) {
        showFatalError("The assignment could not be found.");
        return;
      }

      // enrolledSubjectId from submissionState, not assignment
      enrolledSubjectId =
        submissionState && submissionState.enrolledSubjectId
          ? submissionState.enrolledSubjectId
          : 0;

      // Extract created by
      if (assignment.createdBy) {
        createdBy = assignment.createdBy;
      }

      // Use subjectName from assignment info DTO
      if (assignment.subjectName) {
        subjectName = assignment.subjectName;
      }

      showNotice("");
      renderAssignment();
    } catch (error) {
      if (error && error.status === 401) {
        showFatalError("Your session has expired. Redirecting to login...");
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
        return;
      }

      showFatalError(
        (error && error.description) || "The assignment could not be loaded.",
      );
    }
  }

  async function loadSubmissionState() {
    try {
      const submissionResult =
        await studentApi.getSubmissionState(assignmentId);
      submissionState = submissionResult;
      if (assignment) {
        // Also update enrolledSubjectId from fresh submission state
        enrolledSubjectId =
          submissionState && submissionState.enrolledSubjectId
            ? submissionState.enrolledSubjectId
            : 0;
        renderAssignment();
      }
    } catch (error) {
      showNotice(
        (error && error.description) || "Could not refresh submission status.",
      );
    }
  }

  // --- Wiring ----------------------------------------------------------

  submitButton.addEventListener("click", openSubmitModal);

  load();
})();
