// Student Assignments page. Uses studentApi for all backend requests.

(function () {
  "use strict";

  const PAGE_SIZE = 5;

  const assignmentTabs = document.getElementById("assignmentTabs");
  const subjectFilter = document.getElementById("subjectFilter");
  const assignmentSearch = document.getElementById("assignmentSearch");
  const assignmentResults = document.getElementById("assignmentResults");
  const assignmentsFooter = document.getElementById("assignmentsFooter");
  const assignmentRange = document.getElementById("assignmentRange");
  const assignmentPagination = document.getElementById("assignmentPagination");
  const assignmentsNotice = document.getElementById("assignmentsNotice");

  let allAssignments = [];
  let allSubjects = [];
  let visibleAssignments = [];
  let currentTab = "all";
  let currentPage = 1;
  let searchTimer = null;
  const SEARCH_DELAY_MS = 300;

  let tabButtons = [];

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

  function setBusy(busy) {
    assignmentResults.setAttribute("aria-busy", String(busy));
  }

  function showNotice(message, isInfo = false) {
    assignmentsNotice.textContent = message || "";
    assignmentsNotice.hidden = !message;
    if (isInfo) {
      assignmentsNotice.classList.add("student-assignments-notice--info");
    } else {
      assignmentsNotice.classList.remove("student-assignments-notice--info");
    }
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

  function isNewAssignment(createdAtUtc) {
    const created = parseUtc(createdAtUtc);
    const now = new Date();

    if (Number.isNaN(created.getTime())) {
      return false;
    }

    const diffMs = now.getTime() - created.getTime();
    const diffDays = diffMs / (1000 * 60 * 60 * 24);

    return diffDays >= 0 && diffDays <= 7;
  }

  function statusDotClass(status) {
    switch (status) {
      case "ToDo":
        return "student-assignments-status-dot--todo";
      case "Submitted":
        return "student-assignments-status-dot--submitted";
      case "Graded":
        return "student-assignments-status-dot--graded";
      default:
        return "student-assignments-status-dot--todo";
    }
  }

  function statusLabel(status) {
    switch (status) {
      case "ToDo":
        return "To do";
      case "Submitted":
        return "Submitted";
      case "Graded":
        return "Graded";
      default:
        return status;
    }
  }

  function renderTabs() {
    const tabs = [
      { id: "all", label: "All" },
      { id: "todo", label: "To do" },
      { id: "submitted", label: "Submitted" },
      { id: "graded", label: "Graded" },
    ];

    if (tabButtons.length === 0) {
      assignmentTabs.replaceChildren();

      tabs.forEach((tab, index) => {
        const selected = currentTab === tab.id;
        const button = make(
          "button",
          "student-assignments-tab" + (selected ? " is-selected" : ""),
          tab.label
        );
        button.type = "button";
        button.setAttribute("role", "tab");
        button.setAttribute("aria-selected", String(selected));
        button.setAttribute("data-tab", tab.id);
        button.addEventListener("click", () => handleTabClick(tab.id));
        button.addEventListener("keydown", (event) => handleTabKeydown(event, index));
        assignmentTabs.append(button);
        tabButtons.push(button);
      });
    } else {
      tabs.forEach((tab, index) => {
        const button = tabButtons[index];
        const selected = currentTab === tab.id;
        button.classList.toggle("is-selected", selected);
        button.setAttribute("aria-selected", String(selected));
      });
    }
  }

  function handleTabClick(tabId) {
    if (currentTab === tabId) {
      return;
    }
    currentTab = tabId;
    currentPage = 1;
    renderTabs();
    loadAssignments();
  }

  function handleTabKeydown(event, index) {
    if (event.key === "ArrowRight") {
      event.preventDefault();
      const nextIndex = (index + 1) % tabButtons.length;
      tabButtons[nextIndex].focus();
    } else if (event.key === "ArrowLeft") {
      event.preventDefault();
      const prevIndex = (index - 1 + tabButtons.length) % tabButtons.length;
      tabButtons[prevIndex].focus();
    }
  }

  function renderSubjectOptions() {
    subjectFilter.replaceChildren();

    const allOption = make("option", "", "All subjects");
    allOption.value = "";
    subjectFilter.append(allOption);

    allSubjects.forEach((subject) => {
      const option = make("option", "", subject.subjectName || subject.name);
      option.value = subject.enrolledSubjectId;
      subjectFilter.append(option);
    });
  }

  function renderEmptyState() {
    const state = make("div", "student-assignments-empty");

    const iconTile = make("div", "student-assignments-empty-icon-tile");
    const [iconLight, iconDark] = makeIconPair(
      "student-assignments-empty-icon",
      "./Images/student/assignments/assignment-empty-light.svg",
      "./Images/student/assignments/assignment-empty-dark.svg",
      22
    );
    iconTile.append(iconLight, iconDark);

    const title = make("h2", "student-assignments-empty-title", "No assignments yet");
    const description = make(
      "p",
      "student-assignments-empty-description",
      "When your doctors publish assignments for your subjects, they will show up here."
    );

    state.append(iconTile, title, description);
    assignmentResults.replaceChildren(state);
  }

  function renderNoMatches() {
    const message = make(
      "p",
      "student-assignments-no-matches",
      "No assignments match your filters."
    );
    assignmentResults.replaceChildren(message);
  }

  function hasActiveFilters() {
    return (
      normalize(assignmentSearch.value) !== "" ||
      subjectFilter.value !== "" ||
      currentTab !== "all"
    );
  }

  function renderTable() {
    if (allAssignments.length === 0) {
      if (hasActiveFilters()) {
        renderNoMatches();
      } else {
        renderEmptyState();
      }
      assignmentsFooter.hidden = true;
      return;
    }

    if (visibleAssignments.length === 0) {
      renderNoMatches();
      assignmentsFooter.hidden = true;
      return;
    }

    const pageCount = Math.ceil(visibleAssignments.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageAssignments = visibleAssignments.slice(startIndex, startIndex + PAGE_SIZE);

    const scroll = make("div", "student-assignments-table-scroll");
    const table = make("div", "student-assignments-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", "Assignments");

    const tableHead = make("div", "student-assignments-table-head");
    tableHead.setAttribute("role", "row");
    ["ASSIGNMENT", "SUBJECT", "DEADLINE", "MAX GRADE", "STATUS", "GRADE"].forEach((label) => {
      const cell = make("div", "student-assignments-table-heading", label);
      cell.setAttribute("role", "columnheader");
      tableHead.append(cell);
    });

    const rows = make("div", "student-assignments-table-body");
    rows.setAttribute("role", "rowgroup");

    pageAssignments.forEach((assignment, index) => {
      const row = make("div", "student-assignments-row");
      row.setAttribute("role", "row");
      row.setAttribute("data-assignment-id", assignment.assignmentId);
      row.tabIndex = 0;

      // Assignment cell (name + New pill only)
      const assignmentCell = make("div", "student-assignments-assignment-cell");
      const nameRow = make("div", "student-assignments-assignment-name");
      const name = make("span", "", assignment.assignmentName);
      nameRow.append(name);

      if (isNewAssignment(assignment.createdAtUtc)) {
        const pill = make("span", "student-assignments-new-pill", "New");
        nameRow.append(pill);
      }
      assignmentCell.append(nameRow);

      // Subject cell (separate column)
      const subjectCell = make("div", "student-assignments-subject-cell", assignment.subjectName);

      // Deadline cell
      const deadlineCell = make("div", "student-assignments-deadline-cell");
      const deadline = make("span", "student-assignments-deadline", formatDateTime(assignment.deadlineUtc));
      deadlineCell.append(deadline);

      const relative = make(
        "span",
        "student-assignments-deadline-relative" +
          (getRelativeDeadline(assignment.deadlineUtc) === "Deadline passed" ? " student-assignments-deadline-relative--overdue" : ""),
        getRelativeDeadline(assignment.deadlineUtc)
      );
      deadlineCell.append(relative);

      // Max grade cell
      const maxGradeCell = make(
        "div",
        "student-assignments-max-grade-cell",
        assignment.maxGrade.toString()
      );

      // Status cell
      const statusCell = make("div", "student-assignments-status-cell");
      const dot = make("span", "student-assignments-status-dot " + statusDotClass(assignment.status));
      const label = make("span", "student-assignments-status-label", statusLabel(assignment.status));
      statusCell.append(dot, label);

      // Grade cell
      let gradeText = "\u2014";
      if (assignment.grade !== null && assignment.grade !== undefined) {
        gradeText = assignment.grade + " / " + assignment.maxGrade;
      }
      const gradeCell = make("div", "student-assignments-grade-cell", gradeText);

      row.append(assignmentCell, subjectCell, deadlineCell, maxGradeCell, statusCell, gradeCell);

      // Navigation
      const navigate = () => {
        window.location.href = "./student-assignment-detail.html?assignment=" + encodeURIComponent(assignment.assignmentId);
      };
      row.addEventListener("click", navigate);
      row.addEventListener("keydown", (event) => {
        if (event.key === "Enter" || event.key === " ") {
          event.preventDefault();
          navigate();
        }
      });

      rows.append(row);
    });

    table.append(tableHead, rows);
    scroll.append(table);
    assignmentResults.replaceChildren(scroll);

    renderFooter(startIndex + 1, startIndex + pageAssignments.length, visibleAssignments.length);
    renderPagination(pageCount);
  }

  function renderFooter(start, end, total) {
    assignmentsFooter.hidden = false;
    assignmentRange.textContent =
      total === 0 ? "Showing 0 of 0" : "Showing " + start + "\u2013" + end + " of " + total;
    if (total === 0) {
      assignmentPagination.replaceChildren();
      assignmentPagination.hidden = true;
    }
  }

  function makePageButton(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      "student-assignments-page-button student-assignments-page-button--" + iconName
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);

    const [light, dark] = makeIconPair(
      "student-assignments-page-icon",
      "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-light.svg",
      "./Images/doctor/subjects-chevron-" + (disabled ? "muted" : "active") + "-dark.svg",
      20
    );
    button.append(light, dark);
    button.addEventListener("click", onClick);
    return button;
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
      const button = make("button", "student-assignments-page-button", page);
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

  async function loadAssignments() {
    setBusy(true);
    showNotice("");

    const searchTerm = normalize(assignmentSearch.value);
    const subjectId = subjectFilter.value ? Number(subjectFilter.value) : null;
    let statusFilter = null;

    if (currentTab === "todo") {
      statusFilter = "ToDo";
    } else if (currentTab === "submitted") {
      statusFilter = "Submitted";
    } else if (currentTab === "graded") {
      statusFilter = "Graded";
    }

    try {
      const assignmentsResult = await studentApi.listAssignments({
        assignmentName: searchTerm || undefined,
        enrolledSubjectId: subjectId || undefined,
        status: statusFilter || undefined,
      });

      if (Array.isArray(assignmentsResult)) {
        allAssignments = assignmentsResult;
      } else {
        allAssignments = [];
      }

      applyFilters();
    } catch (error) {
      const message = (error && error.description) || "Could not load assignments.";
      showNotice(message);
      assignmentResults.replaceChildren();
      assignmentsFooter.hidden = true;

      if (error && error.status === 401) {
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
      }
    } finally {
      setBusy(false);
    }
  }

  function applyFilters() {
    // Filtering happens server-side; the response is what the table paginates.
    visibleAssignments = allAssignments;
    renderTable();
  }

  async function loadInitialData() {
    setBusy(true);
    showNotice("");

    try {
      const [assignmentsResult, subjectsResult] = await Promise.allSettled([
        studentApi.listAssignments({}),
        studentApi.listEnrolledSubjects({ status: "joined" }),
      ]);

      if (assignmentsResult.status === "fulfilled") {
        allAssignments = Array.isArray(assignmentsResult.value) ? assignmentsResult.value : [];
      } else {
        allAssignments = [];
        throw assignmentsResult.reason;
      }

      if (subjectsResult.status === "fulfilled") {
        allSubjects = Array.isArray(subjectsResult.value) ? subjectsResult.value : [];
      } else {
        allSubjects = [];
        throw subjectsResult.reason;
      }

      renderTabs();
      renderSubjectOptions();
      applyFilters();
    } catch (error) {
      const message = (error && error.description) || "Could not load assignments.";
      showNotice(message);
      assignmentResults.replaceChildren();
      assignmentsFooter.hidden = true;

      if (error && error.status === 401) {
        setTimeout(() => {
          window.location.href = "./index.html";
        }, 1200);
      }
    } finally {
      setBusy(false);
    }
  }

  assignmentSearch.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(() => {
      currentPage = 1;
      loadAssignments();
    }, SEARCH_DELAY_MS);
  });

  subjectFilter.addEventListener("change", () => {
    currentPage = 1;
    loadAssignments();
  });

  loadInitialData();
})();