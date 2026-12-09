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
  const submissionsEmptyTitle = document.getElementById("submissionsEmptyTitle");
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
    return String(value || "").trim().toLocaleLowerCase();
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
      "./doctor-assignments-subject.html?subject=" + encodeURIComponent(enrolledSubjectId);

    assignmentMeta.replaceChildren(
      make("span", "doctor-assignment-detail-type-chip", submissionTypeLabel(assignment.submissionType)),
      make(
        "span",
        "doctor-assignment-detail-meta-text",
        "Due " +
          formatDateTime(assignment.deadlineUtc) +
          "  \u00b7  Max grade " +
          assignment.maxGrade
      )
    );

    const description = typeof assignment.description === "string" ? assignment.description.trim() : "";

    if (description === "") {
      descriptionContent.textContent = "No description.";
      descriptionContent.classList.add("doctor-assignment-detail-description--muted");
    } else {
      descriptionContent.textContent = description;
      descriptionContent.classList.remove("doctor-assignment-detail-description--muted");
    }

    renderAttachments();
  }

  function renderAttachments() {
    const files = Array.isArray(assignment.attachments) ? assignment.attachments : [];

    attachmentsArea.replaceChildren();
    attachmentsArea.hidden = files.length === 0;

    files.forEach((file) => {
      const row = make("div", "doctor-assignment-detail-attachment-row");
      const nameButton = make("button", "doctor-assignment-detail-attachment-name", file.fileName);
      nameButton.type = "button";
      nameButton.addEventListener("click", () => handleFileAction(file, "view"));

      const deleteButton = make("button", "doctor-assignment-detail-attachment-delete", "");
      deleteButton.type = "button";
      deleteButton.setAttribute("aria-label", "Delete " + file.fileName);
      deleteButton.innerHTML = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><polyline points="3 6 5 6 21 6"></polyline><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"></path></svg>';
      deleteButton.addEventListener("click", () => handleFileAction(file, "delete"));

      row.append(
        make("span", "doctor-assignment-detail-attachment-chip", fileExtension(file.fileName)),
        nameButton,
        deleteButton
      );
      attachmentsArea.append(row);
    });
  }

  function getFileMimeCategory(fileName) {
    const ext = fileExtension(fileName).toLowerCase();
    if (ext === "pdf") return "pdf";
    if (["jpg", "jpeg", "png", "gif", "webp", "svg", "bmp", "ico"].includes(ext)) return "image";
    return "unknown";
  }

  function handleFileAction(file, action) {
    if (action === "delete") {
      confirmModal.show({
        title: "Delete file?",
        message: "Are you sure you want to delete \"" + file.fileName + "\"? This action cannot be undone.",
        confirmText: "Delete",
        cancelText: "Cancel",
        variant: "danger"
      }).then(function (confirmed) {
        if (confirmed) {
          deleteAttachment(file);
        }
      });
      return;
    }

    // action === "view"
    const filename = file.fileName;
    const category = getFileMimeCategory(filename);
    const mimeType = category === "pdf" ? "application/pdf" :
                     category === "image" ? "image/*" : "";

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
          showNotice((error && error.description) || "The file could not be opened.");
        });
      return;
    }

    // For viewable types (PDF/image), show loading modal first
    if (window.fileViewerModal) {
      window.fileViewerModal.show({ filename: filename, mimeType: mimeType, loading: true });
    }

    doctorApi
      .downloadAssignmentFile(enrolledSubjectId, file.fileId)
      .then((result) => {
        const url = URL.createObjectURL(result.blob);
        const downloadFilename = result.filename || filename;

        if (window.fileViewerModal) {
          window.fileViewerModal.setContent({ url: url, filename: downloadFilename, mimeType: mimeType, blob: result.blob })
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
        showNotice((error && error.description) || "The file could not be opened.");
      });
  }

  function deleteAttachment(file) {
    showBusy(true);
    doctorApi
      .removeFileFromAssignment(assignment.id, file.fileId)
      .then(function () {
        // Remove from UI
        assignment.attachments = assignment.attachments.filter(function (f) { return f.fileId !== file.fileId; });
        renderAttachments();
        showNotice("File deleted successfully.");
      })
      .catch(function (error) {
        showNotice((error && error.description) || "The file could not be deleted.");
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

    const percent = current.total > 0 ? Math.round((current.submitted / current.total) * 100) : 0;
    progressFill.style.width = percent + "%";
    progressFill.parentElement.setAttribute("aria-valuenow", String(percent));
  }

  function renderTabs() {
    const current = counts();

    const tabs = [
      { id: "all", label: "All (" + current.total + ")" },
      { id: "not-submitted", label: "Not submitted (" + current.notSubmitted + ")" },
      { id: "to-grade", label: "To grade (" + current.toGrade + ")" },
      { id: "graded", label: "Graded (" + current.graded + ")" },
    ];

    submissionTabs.replaceChildren();

    tabs.forEach((tab) => {
      const selected = currentFilter === tab.id;
      const button = make(
        "button",
        "doctor-assignment-detail-tab" + (selected ? " is-selected" : ""),
        tab.label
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
          normalize(row.studentCardId).includes(term)
      );
    }

    return rows;
  }

  function makeGradingCell(row) {
    const cell = make("div", "doctor-assignment-detail-grading-cell");

    if (row.gradingState === "Graded") {
      cell.append(
        make("span", "doctor-assignment-detail-grading-dot doctor-assignment-detail-grading-dot--graded"),
        make("span", "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-label--graded", "Graded")
      );
    } else if (row.gradingState === "ToGrade") {
      cell.append(
        make("span", "doctor-assignment-detail-grading-dot doctor-assignment-detail-grading-dot--to-grade"),
        make("span", "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-label--to-grade", "To grade")
      );
    } else {
      cell.append(
        make("span", "doctor-assignment-detail-grading-label doctor-assignment-detail-grading-text--not-submitted", "\u2014")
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
        "doctor-assignment-detail-avatar doctor-assignment-detail-avatar--" + avatarTone(index),
        initialsOf(row.studentName)
      ),
      make("span", "doctor-assignment-detail-student-name", row.studentName || "\u2014")
    );

    const gradeText = isGraded(row) ? row.grade + " / " + assignment.maxGrade : "\u2014";
    const chevron = make("td", "doctor-assignment-detail-chevron-cell");
    chevron.append(
      ...makeIconPair(
        "doctor-assignment-detail-chevron",
        "./Images/doctor/subjects-chevron-muted-light.svg",
        "./Images/doctor/subjects-chevron-muted-dark.svg",
        20
      )
    );

    const gradingCell = make("td", "");
    gradingCell.append(makeGradingCell(row));

    rowElement.append(
      studentCell,
      make("td", "doctor-assignment-detail-id-cell", row.studentCardId || "\u2014"),
      make("td", "doctor-assignment-detail-submitted-cell", isSubmitted(row) ? formatDateTime(row.submittedAtUtc) : "Not submitted"),
      make("td", "doctor-assignment-detail-grade-cell", gradeText),
      gradingCell,
      chevron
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
      })
    );

    const windowStart = Math.min(
      Math.max(currentPage - 1, 1),
      Math.max(pageCount - 2, 1)
    );
    const windowEnd = Math.min(windowStart + 2, pageCount);

    for (let page = windowStart; page <= windowEnd; page += 1) {
      const button = make("button", "doctor-assignment-detail-page-button", page);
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
      })
    );
  }

  function makePageButton(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      "doctor-assignment-detail-page-button doctor-assignment-detail-page-button--" + iconName
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);
    button.append(
      ...makeIconPair(
        "doctor-assignment-detail-chevron",
        "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-light.svg",
        "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-dark.svg",
        20
      )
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
      submissionsEmptyText.textContent = "Students will appear here once they submit.";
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
      "Showing " + (startIndex + 1) + "\u2013" + (startIndex + pageRows.length) + " of " + rows.length;
    renderPagination(pageCount);
  }

  // --- Loading ---------------------------------------------------------

  function resolveSubjectName() {
    if (assignment && assignment.enrolledSubjectId) {
      enrolledSubjectId = assignment.enrolledSubjectId;
    } else if (Number.isInteger(enrolledSubjectIdFromQuery) && enrolledSubjectIdFromQuery > 0) {
      enrolledSubjectId = enrolledSubjectIdFromQuery;
    }

    return doctorApi
      .listEnrolledSubjects()
      .then((subjects) => {
        if (!Array.isArray(subjects)) {
          return;
        }

        const match = subjects.find(
          (subject) => String(subject.subjectOwnerId) === String(enrolledSubjectId)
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
      const pageItems = response && Array.isArray(response.items) ? response.items : [];

      total = response && typeof response.totalCount === "number" ? response.totalCount : items.length + pageItems.length;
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
      const link = make("a", "doctor-assignment-detail-back-link", "Back to the subject");
      link.href =
        "./doctor-assignments-subject.html?subject=" +
        encodeURIComponent(enrolledSubjectId || enrolledSubjectIdFromQuery || 0);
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
        showFatalError("Your session has expired. Redirecting to login...", false);
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
        return;
      }

      showFatalError(
        (error && error.description) || "The assignment could not be loaded.",
        error && (error.status === 404 || error.status === 403)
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
      showNotice((error && error.description) || "The PDF could not be generated.");
    } finally {
      generatePdfButton.disabled = false;
      generatePdfButton.textContent = originalLabel;
    }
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

  load();
})();
