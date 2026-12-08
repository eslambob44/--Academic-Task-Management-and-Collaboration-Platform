// Doctor subject assignments page. Uses doctorApi for all backend requests.

(function () {
  "use strict";

  const PAGE_SIZE = 5;
  const SEARCH_DELAY_MS = 300;

  const subjectIdParam = new URLSearchParams(window.location.search).get("subject");
  const enrolledSubjectId = Number(subjectIdParam);

  const breadcrumbSubjectName = document.getElementById("breadcrumbSubjectName");
  const pageHeader = document.getElementById("subjectHeader");
  const subjectHeading = document.getElementById("subjectHeading");
  const subjectStats = document.getElementById("subjectStats");
  const addAssignmentButton = document.getElementById("addAssignmentBtn");
  const generatePdfButton = document.getElementById("generatePdfBtn");
  const assignmentToolbar = document.getElementById("assignmentToolbar");
  const assignmentTabs = document.getElementById("assignmentTabs");
  const assignmentSearch = document.getElementById("assignmentSearch");
  const assignmentsNotice = document.getElementById("assignmentsNotice");
  const tableViewport = document.getElementById("tableViewport");
  const tableHead = document.getElementById("tableHead");
  const assignmentResults = document.getElementById("assignmentResults");
  const assignmentsFooter = document.getElementById("assignmentsFooter");
  const assignmentRange = document.getElementById("assignmentRange");
  const assignmentPagination = document.getElementById("assignmentPagination");

  let allAssignments = [];
  let subjectName = "Assignments";
  let activeTab = "active";
  let searchTerm = "";
  let currentPage = 1;
  let searchTimer = null;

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
    assignmentsNotice.textContent = message || "";
    assignmentsNotice.hidden = !message;
  }

  function normalize(value) {
    return String(value || "").trim().toLocaleLowerCase();
  }

  function parseUtc(isoValue) {
    if (!isoValue) return new Date(NaN);
    const s = String(isoValue).trim();
    return new Date(s.endsWith("Z") ? s : s + "Z");
  }

  function formatDeadline(isoValue) {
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

    return day + " \u00b7 " + time;
  }

  function submissionTypeLabel(type) {
    return type === "Image" ? "Images" : "File";
  }

  function isActiveAssignment(assignment) {
    return new Date(assignment.deadlineUtc).getTime() >= Date.now();
  }

  function activeCount() {
    return allAssignments.filter(isActiveAssignment).length;
  }

  function closedCount() {
    return allAssignments.length - activeCount();
  }

  function rowsForActiveTab() {
    return allAssignments.filter((assignment) =>
      activeTab === "active" ? isActiveAssignment(assignment) : !isActiveAssignment(assignment)
    );
  }

  function filteredRows() {
    const rows = rowsForActiveTab();
    const term = normalize(searchTerm);

    if (!term) {
      return rows;
    }

    return rows.filter((assignment) =>
      normalize(assignment.name).includes(term)
    );
  }

  // --- Header and tabs -------------------------------------------------

  function renderHeader() {
    breadcrumbSubjectName.textContent = subjectName;
    subjectHeading.textContent = subjectName;

    if (allAssignments.length === 0) {
      subjectStats.textContent = "0 assignments";
      return;
    }

    const students = allAssignments[0].acceptedStudentsCount || 0;
    const count = allAssignments.length;
    const assignmentText = count === 1 ? "1 assignment" : count + " assignments";

    subjectStats.textContent = assignmentText + " \u00b7 " + students + " students";
  }

  function renderTabs() {
    assignmentTabs.replaceChildren();

    const tabs = [
      { id: "active", label: "Active (" + activeCount() + ")" },
      { id: "closed", label: "Closed (" + closedCount() + ")" },
    ];

    tabs.forEach((tab) => {
      const selected = activeTab === tab.id;
      const button = make(
        "button",
        "doctor-assignments-subject-tab" + (selected ? " is-selected" : ""),
        tab.label
      );
      button.type = "button";
      button.setAttribute("aria-pressed", String(selected));
      button.addEventListener("click", () => {
        if (activeTab === tab.id) {
          return;
        }

        activeTab = tab.id;
        currentPage = 1;
        renderTabs();
        renderTable();
      });
      assignmentTabs.append(button);
    });
  }

  // --- Table -----------------------------------------------------------

  function makeGradingCell(assignment) {
    const cell = make("div", "doctor-assignments-subject-grading");

    if (assignment.gradingStatus === "Graded") {
      cell.append(
        make("span", "doctor-assignments-subject-grading-dot doctor-assignments-subject-grading-dot--success"),
        make("span", "", "Graded")
      );
    } else if (assignment.gradingStatus === "InGrade") {
      cell.append(
        make("span", "doctor-assignments-subject-grading-dot doctor-assignments-subject-grading-dot--warning"),
        make("span", "", "To grade")
      );
    } else {
      cell.append(make("span", "doctor-assignments-subject-row-secondary", "\u2014"));
    }

    return cell;
  }

  function renderAssignmentRow(assignment) {
    const row = make("button", "doctor-assignments-subject-row");
    row.type = "button";

    const name = make("div", "doctor-assignments-subject-row-name", assignment.name || "Assignment");
    const type = make("div", "", "");
    type.append(
      make("span", "doctor-assignments-subject-row-type", submissionTypeLabel(assignment.submissionType))
    );
    const due = make("div", "doctor-assignments-subject-row-text", formatDeadline(assignment.deadlineUtc));
    const submitted = make(
      "div",
      "doctor-assignments-subject-row-secondary",
      (assignment.submittedStudentsCount || 0) + " of " + (assignment.acceptedStudentsCount || 0)
    );
    const maxGrade = make("div", "doctor-assignments-subject-row-text", assignment.maxGrade);
    const chevron = make("div", "doctor-assignments-subject-chevron-cell");
    chevron.append(
      ...makeIconPair(
        "doctor-assignments-subject-chevron",
        "./Images/doctor/subjects-chevron-muted-light.svg",
        "./Images/doctor/subjects-chevron-muted-dark.svg",
        20
      )
    );

    row.append(name, type, due, submitted, maxGrade, makeGradingCell(assignment), chevron);
    row.addEventListener("click", () => {
      window.location.href =
        "./doctor-assignment-detail.html?assignment=" +
        encodeURIComponent(assignment.assignmentId) +
        "&subject=" +
        encodeURIComponent(enrolledSubjectId);
    });

    return row;
  }

  function renderNoMatches() {
    const message = make(
      "p",
      "doctor-assignments-subject-no-matches",
      "No assignments match your search."
    );
    assignmentResults.replaceChildren(message);
  }

  function subjectCopyName() {
    return subjectName === "Assignments" ? "this subject" : subjectName;
  }

  function renderEmptyState() {
    const state = make("div", "doctor-assignments-subject-empty");
    const iconTile = make("div", "doctor-assignments-subject-empty-tile");
    iconTile.append(
      ...makeIconPair(
        "doctor-assignments-subject-empty-icon",
        "./Images/doctor/assignments/assignment-empty-light.svg",
        "./Images/doctor/assignments/assignment-empty-dark.svg",
        24
      )
    );

    const title = make("h2", "", "No assignments yet");
    const description = make(
      "p",
      "",
      "Create the first assignment for " +
        subjectCopyName() +
        ". Students will see it and submit a file, images or text."
    );
    const plus = make("img");
    plus.src = "./Images/doctor/assignments/assignment-plus.svg";
    plus.alt = "";
    plus.width = 20;
    plus.height = 20;

    const button = make("button", "doctor-assignments-subject-primary-btn");
    button.type = "button";
    button.append(plus, document.createTextNode("Add assignment"));
    button.addEventListener("click", openAddModal);

    state.append(iconTile, title, description, button);
    assignmentResults.replaceChildren(state);
  }

  function renderPagination(pageCount) {
    assignmentPagination.replaceChildren();
    assignmentPagination.hidden = pageCount < 1;

    if (pageCount < 1) {
      return;
    }

    assignmentPagination.append(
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
      const button = make("button", "doctor-assignments-subject-page-btn", page);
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
      assignmentPagination.append(button);
    }

    assignmentPagination.append(
      makePageButton("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderTable();
      })
    );
  }

  function makePageButton(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      "doctor-assignments-subject-page-btn doctor-assignments-subject-page-btn--" + iconName
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);
    button.append(
      ...makeIconPair(
        "doctor-assignments-subject-chevron",
        "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-light.svg",
        "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-dark.svg",
        20
      )
    );
    button.addEventListener("click", onClick);
    return button;
  }

  function renderTable() {
    const rows = filteredRows();

    if (allAssignments.length === 0) {
      tableHead.hidden = true;
      tableViewport.classList.add("is-empty");
      assignmentToolbar.hidden = true;
      assignmentsFooter.hidden = false;
      assignmentRange.textContent = "Showing 0 of 0";
      assignmentPagination.replaceChildren();
      assignmentPagination.hidden = true;
      renderEmptyState();
      return;
    }

    tableHead.hidden = false;
    tableViewport.classList.remove("is-empty");
    assignmentToolbar.hidden = false;

    if (rows.length === 0) {
      assignmentsFooter.hidden = false;
      assignmentRange.textContent = "Showing 0 of 0";
      assignmentPagination.replaceChildren();
      assignmentPagination.hidden = true;
      renderNoMatches();
      return;
    }

    const pageCount = Math.ceil(rows.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageRows = rows.slice(startIndex, startIndex + PAGE_SIZE);

    assignmentResults.replaceChildren(...pageRows.map(renderAssignmentRow));

    assignmentsFooter.hidden = false;
    assignmentRange.textContent =
      "Showing " + (startIndex + 1) + "\u2013" + (startIndex + pageRows.length) + " of " + rows.length;
    renderPagination(pageCount);
  }

  // --- Add assignment --------------------------------------------------

  function openAddModal() {
    if (!window.assignmentModal) {
      return;
    }

    window.assignmentModal.openAdd({
      enrolledSubjectId: enrolledSubjectId,
      subjectName: subjectName,
      onSaved: (result) => {
        const savedName = result && result.assignment ? result.assignment.name : "The assignment";

        window.assignmentSuccess.show({
          title: "Assignment added",
          message: savedName + " has been added to " + subjectCopyName() + ".",
          note: "Returning to the list...",
          duration: 1500,
          onDone: () => {
            activeTab = "active";
            currentPage = 1;
            loadAssignments();
          },
        });
      },
    });
  }

  // --- Load ------------------------------------------------------------

  function hidePageForError() {
    pageHeader.hidden = true;
    assignmentToolbar.hidden = true;
    tableViewport.hidden = true;
    assignmentsFooter.hidden = true;
  }

  function isMissingSubject() {
    return !Number.isInteger(enrolledSubjectId) || enrolledSubjectId < 1;
  }

  async function loadAssignments() {
    if (isMissingSubject()) {
      showNotice("A valid subject is required. Open this page from the assignments list.");
      hidePageForError();
      return;
    }

    assignmentResults.setAttribute("aria-busy", "true");

    const results = await Promise.allSettled([
      doctorApi.listAssignments(enrolledSubjectId),
      doctorApi.listEnrolledSubjects(),
    ]);

    const assignmentResult = results[0];
    const subjectResult = results[1];

    if (subjectResult.status === "fulfilled" && Array.isArray(subjectResult.value)) {
      const match = subjectResult.value.find(
        (subject) => String(subject.subjectOwnerId) === String(enrolledSubjectId)
      );

      if (match && match.name) {
        subjectName = match.name;
      }
    }

    if (assignmentResult.status === "rejected") {
      const error = assignmentResult.reason;
      showNotice((error && error.description) || "This subject could not be found.");
      hidePageForError();

      if (error && error.status === 401) {
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
      }

      return;
    }

    allAssignments = Array.isArray(assignmentResult.value) ? assignmentResult.value : [];
    currentPage = 1;
    assignmentResults.setAttribute("aria-busy", "false");

    showNotice("");
    renderHeader();
    renderTabs();
    renderTable();

    document.title = subjectName + " | UniTask Doctor";
  }

  // --- Wiring ----------------------------------------------------------

  async function generateSubjectPdf() {
    if (isMissingSubject()) {
      showNotice("A valid subject is required. Open this page from the assignments list.");
      return;
    }

    const originalLabel = generatePdfButton.textContent;
    generatePdfButton.disabled = true;
    generatePdfButton.textContent = "Generating...";
    showNotice("");

    try {
      const result = await doctorApi.getSubjectPdf(enrolledSubjectId);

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

  generatePdfButton.addEventListener("click", generateSubjectPdf);

  addAssignmentButton.addEventListener("click", openAddModal);

  assignmentSearch.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(() => {
      searchTerm = assignmentSearch.value;
      currentPage = 1;
      renderTable();
    }, SEARCH_DELAY_MS);
  });

  loadAssignments();
})();
