// Doctor assignment detail page. All backend calls go through doctorApi.

(function () {
  "use strict";

  const PAGE_SIZE = 5;

  const params = new URLSearchParams(window.location.search);
  const assignmentId = Number(params.get("assignment"));
  const enrolledSubjectIdFromQuery = Number(params.get("subject"));

  const breadcrumbSubject = document.getElementById("breadcrumbSubject");
  const breadcrumbAssignment = document.getElementById("breadcrumbAssignment");
  const backLink = document.getElementById("backLink");
  const detailHeader = document.getElementById("detailHeader");
  const detailCards = document.getElementById("detailCards");
  const assignmentTitle = document.getElementById("assignmentTitle");
  const assignmentMeta = document.getElementById("assignmentMeta");
  const editButton = document.getElementById("editButton");
  const generatePdfButton = document.getElementById("generatePdfButton");
  const aiGradeButton = document.getElementById("aiGradeButton");
  const descriptionContent = document.getElementById("descriptionContent");
  const attachmentsArea = document.getElementById("attachmentsArea");
  const submittedValue = document.getElementById("submittedValue");
  const notSubmittedValue = document.getElementById("notSubmittedValue");
  const gradedValue = document.getElementById("gradedValue");
  const toGradeValue = document.getElementById("toGradeValue");
  const progressFill = document.getElementById("progressFill");
  const submissionToolbar = document.getElementById("submissionToolbar");
  const submissionTabs = document.getElementById("submissionTabs");
  const submissionSearch = document.getElementById("submissionSearch");
  const tableNotice = document.getElementById("tableNotice");
  const tableScroll = document.getElementById("tableScroll");
  const tableBody = document.getElementById("tableBody");
  const submissionsEmpty = document.getElementById("submissionsEmpty");
  const submissionsEmptyTitle = document.getElementById(
    "submissionsEmptyTitle",
  );
  const submissionsEmptyText = document.getElementById("submissionsEmptyText");
  const tableFooter = document.getElementById("tableFooter");
  const tableRange = document.getElementById("tableRange");
  const tablePagination = document.getElementById("tablePagination");

  const AVATAR_TONES = ["blue", "teal", "purple", "red", "orange", "cyan"];

  let assignment = null;
  let allSubmissions = [];
  let totalCount = 0;
  let subjectName = "Subject";
  let enrolledSubjectId = 0;
  let currentFilter = "all";
  let searchTerm = "";
  let currentPage = 1;
  let searchTimer = null;

  const SEARCH_DELAY_MS = 250;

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

  function showNotice(message) {
    tableNotice.textContent = message || "";
    tableNotice.hidden = !message;
  }

  function showBusy(busy) {
    tableBody.setAttribute("aria-busy", String(busy));
  }

  function normalize(value) {
    return String(value || "")
      .trim()
      .toLocaleLowerCase();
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

  function submissionTypeLabel(type) {
    return type === "Image" ? "Images" : "File";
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

  function avatarTone(index) {
    return AVATAR_TONES[index % AVATAR_TONES.length];
  }

  function isSubmitted(row) {
    return row.gradingState !== "NotSubmitted";
  }

  function isGraded(row) {
    return row.grade !== null && row.grade !== undefined;
  }

  function fileExtension(fileName) {
    const parts = String(fileName || "").split(".");
    return parts.length > 1 ? parts[parts.length - 1].toUpperCase() : "FILE";
  }

  // --- Header ----------------------------------------------------------

  function renderAssignment() {
    breadcrumbSubject.textContent = subjectName;
    breadcrumbAssignment.textContent = assignment.name;
    assignmentTitle.textContent = assignment.name;
    document.title = assignment.name + " | UniTask Doctor";

    backLink.href =
      "./doctor-assignments-subject.html?subject=" +
      encodeURIComponent(enrolledSubjectId);

    assignmentMeta.replaceChildren(
      make(
        "span",
        "doctor-assignment-detail-type-chip",
        submissionTypeLabel(assignment.submissionType),
      ),
      make(
        "span",
        "doctor-assignment-detail-meta-text",
        "Due " +
          formatDateTime(assignment.deadlineUtc) +
          "  \u00b7  Max grade " +
          assignment.maxGrade,
      ),
    );

    const description =
      typeof assignment.description === "string"
        ? assignment.description.trim()
        : "";

    if (description === "") {
      descriptionContent.textContent = "No description.";
      descriptionContent.classList.add(
        "doctor-assignment-detail-description--muted",
      );
    } else {
      descriptionContent.textContent = description;
      descriptionContent.classList.remove(
        "doctor-assignment-detail-description--muted",
      );
    }

    renderAttachments();
  }

  function renderAttachments() {
    const files = Array.isArray(assignment.attachments)
      ? assignment.attachments
      : [];

    attachmentsArea.replaceChildren();
    attachmentsArea.hidden = files.length === 0;

    files.forEach((file) => {
      const row = make("div", "doctor-assignment-detail-attachment-row");
      const nameButton = make(
        "button",
        "doctor-assignment-detail-attachment-name",
        file.fileName,
      );
      nameButton.type = "button";
      nameButton.addEventListener("click", () =>
        handleFileAction(file, "view"),
      );

      const deleteButton = make(
        "button",
        "doctor-assignment-detail-attachment-delete",
        "",
      );
      deleteButton.type = "button";
      deleteButton.setAttribute("aria-label", "Delete " + file.fileName);
      deleteButton.innerHTML =
        '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><polyline points="3 6 5 6 21 6"></polyline><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"></path></svg>';
      deleteButton.addEventListener("click", () =>
        handleFileAction(file, "delete"),
      );

      row.append(
        make(
          "span",
          "doctor-assignment-detail-attachment-chip",
          fileExtension(file.fileName),
        ),
        nameButton,
        deleteButton,
      );
      attachmentsArea.append(row);
    });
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

  function handleFileAction(file, action) {
    if (action === "delete") {
      confirmModal
        .show({
          title: "Delete file?",
          message:
            'Are you sure you want to delete "' +
            file.fileName +
            '"? This action cannot be undone.',
          confirmText: "Delete",
          cancelText: "Cancel",
          variant: "danger",
        })
        .then(function (confirmed) {
          if (confirmed) {
            deleteAttachment(file);
          }
        });
      return;
    }

    // action === "view"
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
      doctorApi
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

    doctorApi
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

  function deleteAttachment(file) {
    showBusy(true);
    doctorApi
      .removeFileFromAssignment(assignment.id, file.fileId)
      .then(function () {
        // Remove from UI
        assignment.attachments = assignment.attachments.filter(function (f) {
          return f.fileId !== file.fileId;
        });
        renderAttachments();
        showNotice("File deleted successfully.");
      })
      .catch(function (error) {
        showNotice(
          (error && error.description) || "The file could not be deleted.",
        );
      })
      .finally(function () {
        showBusy(false);
      });
  }

  // --- Counters and tabs ----------------------------------------------

  function counts() {
    const submitted = allSubmissions.filter(isSubmitted).length;
    const graded = allSubmissions.filter(isGraded).length;

    return {
      total: totalCount,
      submitted: submitted,
      notSubmitted: totalCount - submitted,
      graded: graded,
      toGrade: submitted - graded,
    };
  }

  function renderCounters() {
    const current = counts();
    submittedValue.textContent = current.submitted + " of " + current.total;
    notSubmittedValue.textContent = String(current.notSubmitted);
    gradedValue.textContent = String(current.graded);
    toGradeValue.textContent = String(current.toGrade);

    const percent =
      current.total > 0
        ? Math.round((current.submitted / current.total) * 100)
        : 0;
    progressFill.style.width = percent + "%";
    progressFill.parentElement.setAttribute("aria-valuenow", String(percent));

    // Enable/disable AI Grade button based on "to grade" submissions
    if (aiGradeButton) {
      aiGradeButton.disabled = current.toGrade === 0;
    }
  }

  function renderTabs() {
    const current = counts();

    const tabs = [
      { id: "all", label: "All (" + current.total + ")" },
      {
        id: "not-submitted",
        label: "Not submitted (" + current.notSubmitted + ")",
      },
      { id: "to-grade", label: "To grade (" + current.toGrade + ")" },
      { id: "graded", label: "Graded (" + current.graded + ")" },
    ];

    submissionTabs.replaceChildren();

    tabs.forEach((tab) => {
      const selected = currentFilter === tab.id;
      const button = make(
        "button",
        "doctor-assignment-detail-tab" + (selected ? " is-selected" : ""),
        tab.label,
      );
      button.type = "button";
      button.setAttribute("aria-pressed", String(selected));
      button.addEventListener("click", () => {
        if (currentFilter === tab.id) {
          return;
        }

        currentFilter = tab.id;
        currentPage = 1;
        renderTabs();
        renderTable();
      });
      submissionTabs.append(button);
    });
  }

  // --- Table -----------------------------------------------------------

  function rowsForFilter() {
    let rows = allSubmissions;

    if (currentFilter === "not-submitted") {
      rows = rows.filter((row) => row.gradingState === "NotSubmitted");
    } else if (currentFilter === "to-grade") {
      rows = rows.filter((row) => row.gradingState === "ToGrade");
    } else if (currentFilter === "graded") {
      rows = rows.filter((row) => row.gradingState === "Graded");
    }

    const term = normalize(searchTerm);

    if (term) {
      rows = rows.filter(
        (row) =>
          normalize(row.studentName).includes(term) ||
          normalize(row.studentCardId).includes(term),
      );
    }

    return rows;
  }

  function makeGradingCell(row) {
    const cell = make("div", "doctor-assignment-detail-grading-cell");

    if (row.gradingState === "Graded") {
      cell.append(
        make(
          "span",
          "doctor-assignment-detail-grading-dot doctor-assignment-detail-grading-dot--graded",
        ),
        make(
          "span",
          "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-label--graded",
          "Graded",
        ),
      );
    } else if (row.gradingState === "ToGrade") {
      cell.append(
        make(
          "span",
          "doctor-assignment-detail-grading-dot doctor-assignment-detail-grading-dot--to-grade",
        ),
        make(
          "span",
          "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-label--to-grade",
          "To grade",
        ),
      );
    } else {
      cell.append(
        make(
          "span",
          "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-text--not-submitted",
          "\u2014",
        ),
      );
    }

    return cell;
  }

  function makeRow(row, index) {
    const rowElement = make("tr", "doctor-assignment-detail-row");
    rowElement.tabIndex = 0;

    const studentCell = make("td", "doctor-assignment-detail-student-cell");
    studentCell.append(
      make(
        "span",
        "doctor-assignment-detail-avatar doctor-assignment-detail-avatar--" +
          avatarTone(index),
        initialsOf(row.studentName),
      ),
      make(
        "span",
        "doctor-assignment-detail-student-name",
        row.studentName || "\u2014",
      ),
    );

    const gradeText = isGraded(row)
      ? row.grade + " / " + assignment.maxGrade
      : "\u2014";
    const chevron = make("td", "doctor-assignment-detail-chevron-cell");
    chevron.append(
      ...makeIconPair(
        "doctor-assignment-detail-chevron",
        "./Images/doctor/subjects-chevron-muted-light.svg",
        "./Images/doctor/subjects-chevron-muted-dark.svg",
        20,
      ),
    );

    const gradingCell = make("td", "");
    gradingCell.append(makeGradingCell(row));

    rowElement.append(
      studentCell,
      make(
        "td",
        "doctor-assignment-detail-id-cell",
        row.studentCardId || "\u2014",
      ),
      make(
        "td",
        "doctor-assignment-detail-submitted-cell",
        isSubmitted(row) ? formatDateTime(row.submittedAtUtc) : "Not submitted",
      ),
      make("td", "doctor-assignment-detail-grade-cell", gradeText),
      gradingCell,
      chevron,
    );

    rowElement.addEventListener("click", () => openReview(row));
    rowElement.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === " ") {
        event.preventDefault();
        openReview(row);
      }
    });

    return rowElement;
  }

  function openReview(row) {
    window.location.href =
      "./doctor-assignment-review.html?assignment=" +
      encodeURIComponent(assignmentId) +
      "&student=" +
      encodeURIComponent(row.studentId) +
      "&subject=" +
      encodeURIComponent(enrolledSubjectId);
  }

  function renderPagination(pageCount) {
    tablePagination.replaceChildren();
    tablePagination.hidden = pageCount < 1;

    if (pageCount < 1) {
      return;
    }

    tablePagination.append(
      makePageButton("Previous page", "previous", currentPage === 1, () => {
        currentPage -= 1;
        renderTable();
      }),
    );

    const windowStart = Math.min(
      Math.max(currentPage - 1, 1),
      Math.max(pageCount - 2, 1),
    );
    const windowEnd = Math.min(windowStart + 2, pageCount);

    for (let page = windowStart; page <= windowEnd; page += 1) {
      const button = make(
        "button",
        "doctor-assignment-detail-page-button",
        page,
      );
      button.type = "button";
      button.setAttribute("aria-label", "Page " + page);

      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }

      button.addEventListener("click", () => {
        currentPage = page;
        renderTable();
      });
      tablePagination.append(button);
    }

    tablePagination.append(
      makePageButton("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderTable();
      }),
    );
  }

  function makePageButton(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      "doctor-assignment-detail-page-button doctor-assignment-detail-page-button--" +
        iconName,
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);
    button.append(
      ...makeIconPair(
        "doctor-assignment-detail-chevron",
        "./Images/doctor/subjects-chevron-" +
          (disabled ? "muted" : "active") +
          "-light.svg",
        "./Images/doctor/subjects-chevron-" +
          (disabled ? "muted" : "active") +
          "-dark.svg",
        20,
      ),
    );
    button.addEventListener("click", onClick);
    return button;
  }

  function renderTable() {
    const rows = rowsForFilter();

    if (allSubmissions.length === 0) {
      tableScroll.hidden = true;
      submissionsEmpty.hidden = false;
      submissionsEmptyTitle.textContent = "No submissions yet";
      submissionsEmptyText.textContent =
        "Students will appear here once they submit.";
      tableFooter.hidden = true;
      return;
    }

    if (rows.length === 0) {
      tableScroll.hidden = true;
      submissionsEmpty.hidden = false;
      submissionsEmptyTitle.textContent = "No students match this filter.";
      submissionsEmptyText.textContent = "Try another tab or search term.";
      tableFooter.hidden = true;
      return;
    }

    tableScroll.hidden = false;
    submissionsEmpty.hidden = true;

    const pageCount = Math.ceil(rows.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageRows = rows.slice(startIndex, startIndex + PAGE_SIZE);

    tableBody.replaceChildren(...pageRows.map(makeRow));

    tableFooter.hidden = false;
    tableRange.textContent =
      "Showing " +
      (startIndex + 1) +
      "\u2013" +
      (startIndex + pageRows.length) +
      " of " +
      rows.length;
    renderPagination(pageCount);
  }

  // --- Loading ---------------------------------------------------------

  function resolveSubjectName() {
    if (assignment && assignment.enrolledSubjectId) {
      enrolledSubjectId = assignment.enrolledSubjectId;
    } else if (
      Number.isInteger(enrolledSubjectIdFromQuery) &&
      enrolledSubjectIdFromQuery > 0
    ) {
      enrolledSubjectId = enrolledSubjectIdFromQuery;
    }

    return doctorApi
      .listEnrolledSubjects()
      .then((subjects) => {
        if (!Array.isArray(subjects)) {
          return;
        }

        const match = subjects.find(
          (subject) =>
            String(subject.subjectOwnerId) === String(enrolledSubjectId),
        );

        if (match && match.name) {
          subjectName = match.name;
        }
      })
      .catch(() => {
        subjectName = subjectName || "Subject";
      });
  }

  async function loadAllSubmissions() {
    const items = [];
    let total = 0;
    let page = 1;

    for (;;) {
      const response = await doctorApi.listSubmissions(assignmentId, page, 100);
      const pageItems =
        response && Array.isArray(response.items) ? response.items : [];

      total =
        response && typeof response.totalCount === "number"
          ? response.totalCount
          : items.length + pageItems.length;
      items.push(...pageItems);

      if (pageItems.length === 0 || items.length >= total) {
        return { items: items, totalCount: total };
      }

      page += 1;
    }
  }

  function hideDetailForError() {
    detailHeader.hidden = true;
    detailCards.hidden = true;
    submissionToolbar.hidden = true;
    tableScroll.hidden = true;
    submissionsEmpty.hidden = true;
    tableFooter.hidden = true;
  }

  function showFatalError(message, withBackLink) {
    hideDetailForError();
    showNotice(message);

    if (withBackLink) {
      const link = make(
        "a",
        "doctor-assignment-detail-back-link",
        "Back to the subject",
      );
      link.href =
        "./doctor-assignments-subject.html?subject=" +
        encodeURIComponent(
          enrolledSubjectId || enrolledSubjectIdFromQuery || 0,
        );
      tableNotice.append(document.createElement("br"), link);
    }
  }

  async function load() {
    if (!Number.isInteger(assignmentId) || assignmentId < 1) {
      showFatalError("A valid assignment is required.", true);
      return;
    }

    try {
      assignment = await doctorApi.getAssignment(assignmentId);
      await resolveSubjectName();

      const result = await loadAllSubmissions();
      allSubmissions = result.items;
      totalCount = result.totalCount;

      showNotice("");
      renderAssignment();
      renderCounters();
      renderTabs();
      renderTable();
    } catch (error) {
      if (error && error.status === 401) {
        showFatalError(
          "Your session has expired. Redirecting to login...",
          false,
        );
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
        return;
      }

      showFatalError(
        (error && error.description) || "The assignment could not be loaded.",
        error && (error.status === 404 || error.status === 403),
      );
    }
  }

  // --- Wiring ----------------------------------------------------------

  async function generateAssignmentPdf() {
    if (!Number.isInteger(assignmentId) || assignmentId < 1) {
      return;
    }

    const originalLabel = generatePdfButton.textContent;
    generatePdfButton.disabled = true;
    generatePdfButton.textContent = "Generating...";
    showNotice("");

    try {
      const result = await doctorApi.getAssignmentPdf(assignmentId);

      if (!window.fileViewerModal) {
        showNotice("The PDF preview is unavailable on this page.");
        return;
      }

      window.fileViewerModal.show({
        filename: result.filename,
        mimeType: "application/pdf",
        loading: true,
      });

      const url = URL.createObjectURL(result.blob);
      window.fileViewerModal
        .setContent({
          url: url,
          filename: result.filename,
          mimeType: "application/pdf",
          blob: result.blob,
        })
        .finally(function () {
          URL.revokeObjectURL(url);
        });
    } catch (error) {
      if (window.fileViewerModal) {
        window.fileViewerModal.hide();
      }
      showNotice(
        (error && error.description) || "The PDF could not be generated.",
      );
    } finally {
      generatePdfButton.disabled = false;
      generatePdfButton.textContent = originalLabel;
    }
  }

  // --- AI Grading Modal --------------------------------------------------

  let aiGradingModalState = {
    assignmentId: 0,
    instructions: "",
    modelAnswerFileId: null,
    modelAnswerFileName: "",
    modelAnswerFileSize: 0,
    modelAnswerWebViewLink: "",
    modelAnswerMimeType: "",
    busy: false,
    pollTimer: null,
  };

  // The hidden file input of the open AI grading modal. It must be reachable
  // from handleModelAnswerFileSelect and renderModelAnswerFile, so it cannot
  // stay a local of openAiGradingModal.
  let aiGradingFileInput = null;

  function formatSize(bytes) {
    if (typeof bytes !== "number" || !Number.isFinite(bytes) || bytes < 0) {
      return "";
    }
    if (bytes >= 1024 * 1024) {
      const mb = bytes / (1024 * 1024);
      return mb >= 10 ? Math.round(mb) + " MB" : mb.toFixed(1) + " MB";
    }
    if (bytes >= 1024) {
      return Math.round(bytes / 1024) + " KB";
    }
    return bytes + " B";
  }

  function fileIcon(fileName) {
    const ext = String(fileName || "")
      .split(".")
      .pop()
      .toLowerCase();
    if (ext === "pdf") {
      return '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"></path><polyline points="14 2 14 8 20 8"></polyline><line x1="16" y1="13" x2="8" y2="13"></line><line x1="16" y1="17" x2="8" y2="17"></line><polyline points="10 9 9 9 8 9"></polyline></svg>';
    }
    if (
      ["jpg", "jpeg", "png", "gif", "webp", "svg", "bmp", "ico"].includes(ext)
    ) {
      return '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="2" ry="2"></rect><circle cx="8.5" cy="8.5" r="1.5"></circle><polyline points="21 15 16 10 5 21"></polyline></svg>';
    }
    return '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"></path><polyline points="14 2 14 8 20 8"></polyline></svg>';
  }

  function openAiGradingModal() {
    if (!assignment || aiGradingModalState.busy) {
      return;
    }

    aiGradingModalState.assignmentId = assignmentId;
    aiGradingModalState.instructions = "";
    aiGradingModalState.modelAnswerFileId = null;
    aiGradingModalState.modelAnswerFileName = "";
    aiGradingModalState.modelAnswerFileSize = 0;
    aiGradingModalState.modelAnswerWebViewLink = "";
    aiGradingModalState.modelAnswerMimeType = "";

    const root = document.getElementById("assignmentModalRoot");
    if (!root) {
      return;
    }

    // Build modal markup
    const overlay = make("div", "ai-grading-modal-overlay");
    const dialog = make("article", "ai-grading-modal");
    dialog.setAttribute("role", "dialog");
    dialog.setAttribute("aria-modal", "true");
    dialog.setAttribute("aria-labelledby", "aiGradingModalTitle");

    // Header
    const header = make("header", "ai-grading-modal-header");
    const title = make(
      "h2",
      "ai-grading-modal-title",
      "AI Grading Preferences",
    );
    title.id = "aiGradingModalTitle";

    header.append(title);

    // Error banner
    const errorBanner = make("p", "ai-grading-modal-error");
    errorBanner.setAttribute("role", "alert");
    errorBanner.hidden = true;

    // Instructions field
    const instructionsField = make("div", "ai-grading-modal-field");
    const instructionsLabel = make(
      "label",
      "ai-grading-modal-label",
      "Grading Instructions",
    );
    instructionsLabel.htmlFor = "aiGradingInstructions";
    const instructionsTextarea = make("textarea", "ai-grading-modal-textarea");
    instructionsTextarea.id = "aiGradingInstructions";
    instructionsTextarea.placeholder =
      "Describe how the AI should grade submissions (e.g., rubric, key points, partial credit rules)...";
    instructionsTextarea.addEventListener("input", () => {
      aiGradingModalState.instructions = instructionsTextarea.value.trim();
      clearFieldError(instructionsTextarea, instructionsError);
    });
    const instructionsError = make("p", "ai-grading-modal-field-error");
    instructionsError.hidden = true;
    instructionsField.append(
      instructionsLabel,
      instructionsTextarea,
      instructionsError,
    );

    // Model answer file section
    const modelAnswerField = make("div", "ai-grading-modal-field");
    const modelAnswerLabel = make(
      "label",
      "ai-grading-modal-label",
      "Model Answer File",
    );
    modelAnswerField.append(modelAnswerLabel);

    const dropzone = make("button", "assignment-modal-dropzone");
    dropzone.type = "button";
    dropzone.setAttribute("aria-label", "Upload model answer file");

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

    const dropzoneTitle = make("p", "assignment-modal-dropzone-title", "Attach file");
    const dropzoneHint = make(
      "p",
      "assignment-modal-dropzone-hint",
      "PDF, DOCX, TXT, or images · up to 25 MB",
    );

    dropzone.append(
      dropzoneIconLight,
      dropzoneIconDark,
      dropzoneTitle,
      dropzoneHint,
    );
    dropzone.addEventListener("click", () => {
      if (!aiGradingModalState.busy) {
        fileInput.click();
      }
    });

    const fileInput = make("input");
    fileInput.type = "file";
    fileInput.hidden = true;
    fileInput.accept = ".pdf,.doc,.docx,.txt,.jpg,.jpeg,.png,.gif,.webp";
    fileInput.addEventListener("change", handleModelAnswerFileSelect);
    aiGradingFileInput = fileInput;

    const fileList = make("div", "ai-grading-files");

    modelAnswerField.append(dropzone, fileInput, fileList);

    // Footer
    const footer = make("footer", "ai-grading-modal-footer");
    const cancelButton = make("button", "ai-grading-modal-button", "Cancel");
    cancelButton.type = "button";
    cancelButton.addEventListener("click", closeAiGradingModal);
    const primaryButton = make(
      "button",
      "ai-grading-modal-button ai-grading-modal-button--primary",
      "Start AI Grading",
    );
    primaryButton.type = "button";
    primaryButton.id = "aiGradingStartButton";
    primaryButton.addEventListener("click", handleAiGradingStart);
    footer.append(cancelButton, primaryButton);

    dialog.append(
      header,
      errorBanner,
      instructionsField,
      modelAnswerField,
      footer,
    );
    overlay.append(dialog);
    root.replaceChildren(overlay);
    root.hidden = false;

    // Focus trap / ESC handling
    function onKeyDown(e) {
      if (e.key === "Escape" && !aiGradingModalState.busy) {
        closeAiGradingModal();
      }
    }
    document.addEventListener("keydown", onKeyDown);
    dialog._onKeyDown = onKeyDown;

    // Click overlay to close
    overlay.addEventListener("mousedown", (e) => {
      if (e.target === overlay && !aiGradingModalState.busy) {
        closeAiGradingModal();
      }
    });

    // Load existing preference
    loadAiGradingPreference();

    instructionsTextarea.focus();
  }

  function closeAiGradingModal() {
    const root = document.getElementById("assignmentModalRoot");
    if (!root) return;

    const dialog = root.querySelector(".ai-grading-modal");
    if (dialog && dialog._onKeyDown) {
      document.removeEventListener("keydown", dialog._onKeyDown);
    }

    // Clear any polling
    if (aiGradingModalState.pollTimer) {
      window.clearTimeout(aiGradingModalState.pollTimer);
      aiGradingModalState.pollTimer = null;
    }

    aiGradingFileInput = null;

    root.hidden = true;
    root.replaceChildren();
  }

  function loadAiGradingPreference() {
    doctorApi
      .getAiGradingPreference(aiGradingModalState.assignmentId)
      .then((pref) => {
        if (!pref) return;

        const instructionsTextarea = document.getElementById(
          "aiGradingInstructions",
        );
        if (instructionsTextarea && pref.doctorInstructions) {
          instructionsTextarea.value = pref.doctorInstructions;
          aiGradingModalState.instructions = pref.doctorInstructions.trim();
        }

        if (pref.modelAnswerFileId) {
          aiGradingModalState.modelAnswerFileId = pref.modelAnswerFileId;
          aiGradingModalState.modelAnswerFileName =
            pref.fileName || pref.modelAnswerFileName || "Model Answer";
          aiGradingModalState.modelAnswerFileSize = pref.sizeInBytes || 0;
          aiGradingModalState.modelAnswerWebViewLink = pref.webViewLink || "";
          aiGradingModalState.modelAnswerMimeType = pref.mimeType || "";
          renderModelAnswerFile();
        }
      })
      .catch((error) => {
        // Ignore 404 - no preference set yet
        if (error.status !== 404) {
          showModalError(
            (error && error.description) ||
              "Could not load AI grading preferences.",
          );
        }
      });
  }

  function handleModelAnswerFileSelect() {
    const input = aiGradingFileInput;
    if (!input) return;

    const file = input.files && input.files[0];
    if (!file) return;

    // Validate file type
    const allowedTypes = [
      "application/pdf",
      "application/msword",
      "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
      "text/plain",
      "image/jpeg",
      "image/png",
      "image/gif",
      "image/webp",
    ];
    if (!allowedTypes.includes(file.type)) {
      showModalError(
        "Invalid file type. Allowed: PDF, DOC, DOCX, TXT, JPG, PNG, GIF, WEBP.",
      );
      input.value = "";
      return;
    }

    // Validate file size (25 MB)
    if (file.size > 25 * 1024 * 1024) {
      showModalError("File is too large. Maximum size is 25 MB.");
      input.value = "";
      return;
    }

    // Upload file
    setBusy(true, "Uploading...");
    doctorApi
      .uploadAiGradingFile(aiGradingModalState.assignmentId, file)
      .then((response) => {
        aiGradingModalState.modelAnswerFileId = response.fileId;
        aiGradingModalState.modelAnswerFileName =
          response.fileName || file.name;
        aiGradingModalState.modelAnswerFileSize =
          response.sizeInBytes || file.size;
        aiGradingModalState.modelAnswerWebViewLink = response.webViewLink || "";
        aiGradingModalState.modelAnswerMimeType = response.mimeType || file.type || "";
        renderModelAnswerFile();
      })
      .catch((error) => {
        showModalError(
          (error && error.description) || "Failed to upload model answer file.",
        );
      })
      .finally(() => {
        setBusy(false);
        input.value = "";
      });
  }

  function renderModelAnswerFile() {
    const dropzone = document.querySelector(".assignment-modal-dropzone");
    const fileList = document.querySelector(".ai-grading-files");

    if (aiGradingModalState.modelAnswerFileId) {
      dropzone.classList.add("has-file");

      // Update dropzone content to show "File uploaded" state
      dropzone.querySelector(".assignment-modal-dropzone-title").textContent =
        "File uploaded";
      dropzone.querySelector(".assignment-modal-dropzone-hint").textContent =
        "Click to replace";

      // Render file in the file list
      fileList.innerHTML = "";
      const fileRow = make("div", "ai-grading-file");

      // File chip with extension
      const ext =
        aiGradingModalState.modelAnswerFileName
          .split(".")
          .pop()
          .toUpperCase() || "FILE";
      const chip = make("span", "ai-grading-file-chip", ext);

      // File text
      const textDiv = make("div", "ai-grading-file-text");
      const nameSpan = make(
        "span",
        "ai-grading-file-name",
        escapeHtml(aiGradingModalState.modelAnswerFileName),
      );
      const metaDiv = make("div", "ai-grading-file-meta");
      metaDiv.append(
        make("span", "", formatSize(aiGradingModalState.modelAnswerFileSize)),
      );
      const viewBtn = make("a", "ai-grading-file-link", "View file");
      viewBtn.addEventListener("click", (event) => {
        event.preventDefault();
        downloadAiGradingModelAnswerFile();
      });
      metaDiv.append(viewBtn);
      textDiv.append(nameSpan, metaDiv);

      // Actions
      const actionsDiv = make("div", "ai-grading-file-actions");
      const replaceBtn = make("button", "ai-grading-file-action", "Replace");
      replaceBtn.type = "button";
      replaceBtn.addEventListener("click", () => {
        if (aiGradingFileInput) {
          aiGradingFileInput.click();
        }
      });
      const removeBtn = make(
        "button",
        "ai-grading-file-action ai-grading-file-action--danger",
        "Remove",
      );
      removeBtn.type = "button";
      removeBtn.addEventListener("click", removeModelAnswerFile);
      actionsDiv.append(replaceBtn, removeBtn);

      fileRow.append(chip, textDiv, actionsDiv);
      fileList.append(fileRow);
    } else {
      dropzone.classList.remove("has-file");

      // Reset dropzone content
      dropzone.querySelector(".assignment-modal-dropzone-title").textContent =
        "Attach file";
      dropzone.querySelector(".assignment-modal-dropzone-hint").textContent =
        "PDF, DOCX, TXT, or images · up to 25 MB";

      fileList.innerHTML = "";
    }
  }

  function downloadAiGradingModelAnswerFile() {
    if (!aiGradingModalState.modelAnswerFileId) return;

    doctorApi
      .downloadAiGradingFile(aiGradingModalState.assignmentId)
      .then((result) => {
        const url = URL.createObjectURL(result.blob);
        const downloadFilename =
          result.filename || aiGradingModalState.modelAnswerFileName || "Model Answer";
        const link = document.createElement("a");
        link.href = url;
        link.download = downloadFilename;
        document.body.append(link);
        link.click();
        link.remove();
        URL.revokeObjectURL(url);
      })
      .catch((error) => {
        showModalError(
          (error && error.description) || "The model answer file could not be downloaded.",
        );
      });
  }

  function removeModelAnswerFile() {
    aiGradingModalState.modelAnswerFileId = null;
    aiGradingModalState.modelAnswerFileName = "";
    aiGradingModalState.modelAnswerFileSize = 0;
    aiGradingModalState.modelAnswerWebViewLink = "";
    aiGradingModalState.modelAnswerMimeType = "";
    renderModelAnswerFile();
  }

  function handleAiGradingStart() {
    const instructionsTextarea = document.getElementById(
      "aiGradingInstructions",
    );
    const instructionsError = document.querySelector(".ai-grading-modal-field-error");

    // Validate
    let hasError = false;

    if (!aiGradingModalState.instructions) {
      showFieldError(
        instructionsTextarea,
        instructionsError,
        "Grading instructions are required.",
      );
      hasError = true;
    } else {
      clearFieldError(instructionsTextarea, instructionsError);
    }

    if (!aiGradingModalState.modelAnswerFileId) {
      showModalError("A model answer file is required.");
      hasError = true;
    }

    if (hasError) return;

    // Save preference and start job
    setBusy(true, "Saving preferences...");

    doctorApi
      .createOrUpdateAiGradingPreference(aiGradingModalState.assignmentId, {
        doctorInstructions: aiGradingModalState.instructions,
        modelAnswerFileId: aiGradingModalState.modelAnswerFileId,
      })
      .then(() => doctorApi.startAiGradingJob(aiGradingModalState.assignmentId))
      .then((response) => {
        const jobId = response.jobId;
        if (jobId) {
          showStartSuccessModal();
          setBusy(false);
          return;
        } else {
          throw { description: "Failed to start AI grading job." };
        }
      })
      .catch((error) => {
        // Log detailed error for debugging
        console.error("AI Grading Start Error:", {
          status: error?.status,
          errorCode: error?.errorCode,
          description: error?.description,
          message: error?.message,
        });
        showModalError(
          (error && error.description) || "Failed to start AI grading.",
        );
      })
      .finally(() => {
        setBusy(false);
      });
  }

  function pollAiGradingJob(jobId) {
    const POLL_INTERVAL_MS = 3000;

    function checkStatus() {
      doctorApi
        .getAiGradingJobStatus(jobId)
        .then((job) => {
          if (job.status === 2) {
            // Completed
            showAiGradingSuccess(job);
          } else if (job.status === 3) {
            // Failed
            showAiGradingFail(job.errorMessage || "AI grading job failed.");
          } else {
            // Still running - poll again
            aiGradingModalState.pollTimer = window.setTimeout(
              checkStatus,
              POLL_INTERVAL_MS,
            );
          }
        })
        .catch((error) => {
          showAiGradingFail(
            (error && error.description) ||
              "Failed to check AI grading status.",
          );
        });
    }

    checkStatus();
  }

  function showAiGradingSuccess(job) {
    const root = document.getElementById("assignmentModalRoot");
    if (!root) return;

    const overlay = make("div", "ai-grading-success-overlay");
    const card = make("div", "ai-grading-success-card");
    card.setAttribute("role", "status");
    card.setAttribute("aria-live", "polite");

    const mark = make("div", "ai-grading-success-mark");
    mark.setAttribute("aria-hidden", "true");
    mark.textContent = "✓";

    const title = make("p", "ai-grading-success-title", "AI Grading Completed");
    const message = make(
      "p",
      "ai-grading-success-message",
      `${job.submissionGradesCount || 0} submissions have been graded.`,
    );
    const note = make(
      "p",
      "ai-grading-success-note",
      "You can review the grades in the submissions list.",
    );

    card.append(mark, title, message, note);
    overlay.append(card);
    root.replaceChildren(overlay);
    root.hidden = false;

    // Focus the overlay for keyboard users
    overlay.focus();

    // Close on click or Escape
    function closeSuccess() {
      root.hidden = true;
      root.replaceChildren();
      document.removeEventListener("keydown", onSuccessKeyDown);
      overlay.removeEventListener("click", onOverlayClick);
    }

    function onSuccessKeyDown(e) {
      if (e.key === "Escape") closeSuccess();
    }
    function onOverlayClick(e) {
      if (e.target === overlay) closeSuccess();
    }

    document.addEventListener("keydown", onSuccessKeyDown);
    overlay.addEventListener("click", onOverlayClick);
  }

  function showStartSuccessModal() {
    const root = document.getElementById("assignmentModalRoot");
    if (!root) return;

    const overlay = make("div", "ai-grading-success-overlay");
    const card = make("div", "ai-grading-success-card");
    card.setAttribute("role", "status");
    card.setAttribute("aria-live", "polite");

    const mark = make("div", "ai-grading-success-mark");
    mark.setAttribute("aria-hidden", "true");
    mark.textContent = "✓";

    const title = make("p", "ai-grading-success-title", "AI Grading Completed");
    const message = make(
      "p",
      "ai-grading-success-message",
      "Email will be sent to you when grading finish.",
    );
    const note = make(
      "p",
      "ai-grading-success-note",
      "You will receive an email with the grading report once the job completes.",
    );

    const footer = make("div", "ai-grading-success-footer");
    const closeButton = make(
      "button",
      "ai-grading-success-button",
      "Close",
    );
    closeButton.type = "button";
    closeButton.addEventListener("click", () => {
      root.hidden = true;
      root.replaceChildren();
      document.removeEventListener("keydown", onSuccessKeyDown);
      overlay.removeEventListener("click", onOverlayClick);
    });
    footer.append(closeButton);

    card.append(mark, title, message, note, footer);
    overlay.append(card);
    root.replaceChildren(overlay);
    root.hidden = false;

    // Focus the overlay for keyboard users
    overlay.focus();

    function closeSuccess() {
      root.hidden = true;
      root.replaceChildren();
      document.removeEventListener("keydown", onSuccessKeyDown);
      overlay.removeEventListener("click", onOverlayClick);
    }

    function onSuccessKeyDown(e) {
      if (e.key === "Escape") closeSuccess();
    }
    function onOverlayClick(e) {
      if (e.target === overlay) closeSuccess();
    }

    document.addEventListener("keydown", onSuccessKeyDown);
    overlay.addEventListener("click", onOverlayClick);
  }

  function showAiGradingFail(errorMessage) {
    const root = document.getElementById("assignmentModalRoot");

    if (!root) return;

    const overlay = make("div", "ai-grading-fail-overlay");
    const card = make("div", "ai-grading-fail-card");
    card.setAttribute("role", "alertdialog");
    card.setAttribute("aria-modal", "true");

    const mark = make("div", "ai-grading-fail-mark");
    mark.setAttribute("aria-hidden", "true");
    mark.innerHTML =
      '<svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="12" cy="12" r="10"></circle><line x1="15" y1="9" x2="9" y2="15"></line><line x1="9" y1="9" x2="15" y2="15"></line></svg>';

    const title = make("p", "ai-grading-fail-title", "AI Grading Failed");
    const message = make(
      "p",
      "ai-grading-fail-message",
      "The AI grading job could not be completed.",
    );
    const errorDiv = make("p", "ai-grading-fail-error", errorMessage);

    const footer = make("div", "ai-grading-fail-footer");
    const retryButton = make(
      "button",
      "ai-grading-fail-button ai-grading-fail-button--primary",
      "Try Again",
    );
    retryButton.type = "button";
    retryButton.addEventListener("click", () => {
      root.hidden = true;
      root.replaceChildren();
      openAiGradingModal();
    });
    const closeButton = make("button", "ai-grading-fail-button", "Close");
    closeButton.type = "button";
    closeButton.addEventListener("click", () => {
      root.hidden = true;
      root.replaceChildren();
    });
    footer.append(retryButton, closeButton);

    card.append(mark, title, message, errorDiv, footer);
    overlay.append(card);
    root.replaceChildren(overlay);
    root.hidden = false;

    // Focus trap
    retryButton.focus();

    function onKeyDown(e) {
      if (e.key === "Escape") {
        root.hidden = true;
        root.replaceChildren();
        document.removeEventListener("keydown", onKeyDown);
      }
    }
    document.addEventListener("keydown", onKeyDown);

    overlay.addEventListener("click", (e) => {
      if (e.target === overlay) {
        root.hidden = true;
        root.replaceChildren();
        document.removeEventListener("keydown", onKeyDown);
      }
    });
  }

  function showModalError(message) {
    const errorBanner = document.querySelector(".ai-grading-modal-error");
    if (errorBanner) {
      errorBanner.textContent = message;
      errorBanner.hidden = false;
    }
  }

  function clearModalError() {
    const errorBanner = document.querySelector(".ai-grading-modal-error");
    if (errorBanner) {
      errorBanner.textContent = "";
      errorBanner.hidden = true;
    }
  }

  function showFieldError(input, errorNode, message) {
    errorNode.textContent = message;
    errorNode.hidden = false;
    input.setAttribute("aria-invalid", "true");
  }

  function clearFieldError(input, errorNode) {
    errorNode.textContent = "";
    errorNode.hidden = true;
    input.removeAttribute("aria-invalid");
  }

  function setBusy(busy, label) {
    aiGradingModalState.busy = busy;
    const startButton = document.getElementById("aiGradingStartButton");
    const cancelButton = document.querySelector(
      ".ai-grading-modal-footer .ai-grading-modal-button:not(.ai-grading-modal-button--primary)",
    );
    const instructionsTextarea = document.getElementById(
      "aiGradingInstructions",
    );
    const dropzone = document.querySelector(".assignment-modal-dropzone");

    if (startButton) {
      startButton.disabled = busy;
      startButton.textContent = busy
        ? label || "Processing..."
        : "Start AI Grading";
    }
    if (cancelButton) cancelButton.disabled = busy;
    if (instructionsTextarea) instructionsTextarea.disabled = busy;
    if (dropzone) dropzone.disabled = busy;
    if (aiGradingFileInput) aiGradingFileInput.disabled = busy;
  }

  function escapeHtml(text) {
    const div = document.createElement("div");
    div.textContent = text;
    return div.innerHTML;
  }

  generatePdfButton.addEventListener("click", generateAssignmentPdf);

  editButton.addEventListener("click", () => {
    if (!assignment || !window.assignmentModal) {
      return;
    }

    window.assignmentModal.openEdit({
      assignment: assignment,
      subjectName: subjectName,
      onSaved: () => {
        window.assignmentSuccess.show({
          title: "Assignment updated",
          message: assignment.name + " has been updated.",
          note: "Returning to the list...",
          duration: 1500,
          onDone: () => {
            window.location.reload();
          },
        });
      },
    });
  });

  submissionSearch.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(() => {
      searchTerm = submissionSearch.value;
      currentPage = 1;
      renderTable();
    }, SEARCH_DELAY_MS);
  });

  if (aiGradeButton) {
    aiGradeButton.addEventListener("click", openAiGradingModal);
  }

  load();
})();
