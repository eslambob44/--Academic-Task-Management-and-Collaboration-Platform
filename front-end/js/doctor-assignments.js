// Doctor Assignments page. Uses doctorApi for all backend requests.

(function () {
  "use strict";

  const PAGE_SIZE = 5;

  const departmentFilters = document.getElementById("departmentFilters");
  const assignmentSearch = document.getElementById("assignmentSearch");
  const assignmentResults = document.getElementById("assignmentResults");
  const assignmentsFooter = document.getElementById("assignmentsFooter");
  const assignmentRange = document.getElementById("assignmentRange");
  const assignmentPagination = document.getElementById("assignmentPagination");
  const assignmentsNotice = document.getElementById("assignmentsNotice");

  let allCounts = [];
  let allEnrolled = [];
  let visibleSubjects = [];
  let selectedDepartment = null;
  let currentPage = 1;
  let searchTimer = null;
  const SEARCH_DELAY_MS = 300;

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

  function showNotice(message) {
    assignmentsNotice.textContent = message || "";
    assignmentsNotice.hidden = !message;
  }

  function normalize(value) {
    return String(value || "").trim().toLocaleLowerCase();
  }

  function getDepartments() {
    const departments = new Set();
    allEnrolled.forEach((subject) => {
      if (subject.departmentNames && Array.isArray(subject.departmentNames)) {
        subject.departmentNames.forEach((name) => {
          const trimmed = String(name || "").trim();
          if (trimmed) {
            departments.add(trimmed);
          }
        });
      } else if (subject.departmentNames && typeof subject.departmentNames === "string") {
        const trimmed = String(subject.departmentNames || "").trim();
        if (trimmed) {
          departments.add(trimmed);
        }
      }
    });
    return Array.from(departments).sort();
  }

  function renderDepartmentFilters() {
    departmentFilters.replaceChildren();

    const departments = getDepartments();

    if (departments.length === 0) {
      departmentFilters.hidden = true;
      return;
    }

    departmentFilters.hidden = false;

    const allButton = makeFilterButton("All", selectedDepartment === null, null);
    departmentFilters.append(allButton);

    departments.forEach((dept) => {
      departmentFilters.append(
        makeFilterButton(dept, selectedDepartment === dept, dept)
      );
    });
  }

  function makeFilterButton(label, selected, department) {
    const button = make(
      "button",
      "doctor-assignments-filter" + (selected ? " is-selected" : ""),
      label
    );
    button.type = "button";
    button.setAttribute("aria-pressed", String(selected));
    button.addEventListener("click", () => {
      window.clearTimeout(searchTimer);
      selectedDepartment = department;
      currentPage = 1;
      renderDepartmentFilters();
      applyFilters();
    });
    return button;
  }

  function renderEmptyState() {
    const state = make("div", "doctor-assignments-empty");

    const iconTile = make("div", "doctor-assignments-empty-icon-tile");
    const [iconLight, iconDark] = makeIconPair(
      "doctor-assignments-empty-icon",
      "./Images/doctor/assignments/assignment-empty-light.svg",
      "./Images/doctor/assignments/assignment-empty-dark.svg",
      24
    );
    iconTile.append(iconLight, iconDark);

    const title = make("h2", "doctor-assignments-empty-title", "No subjects yet");
    const description = make(
      "p",
      "doctor-assignments-empty-description",
      "Assignments are created inside a subject you teach. Add a subject first, then come back here."
    );
    const button = make(
      "a",
      "doctor-assignments-empty-button",
      "Go to Subjects"
    );
    button.href = "./doctor-subjects.html";

    state.append(iconTile, title, description, button);
    assignmentResults.replaceChildren(state);
  }

  function renderNoMatches() {
    const message = make(
      "p",
      "doctor-assignments-no-matches",
      "No subjects match your search."
    );
    assignmentResults.replaceChildren(message);
  }

  function formatAssignmentCount(count) {
    return count === 1 ? "1 assignment" : count + " assignments";
  }

  function renderSubjectRow(subject) {
    const row = make("button", "doctor-assignments-row");
    row.type = "button";
    row.setAttribute("data-enrolled-subject-id", subject.enrolledSubjectId);

    const subjectCell = make("div", "doctor-assignments-subject-cell");
    const name = make(
      "span",
      "doctor-assignments-subject-name",
      subject.subjectName || "Subject"
    );
    const department = make(
      "span",
      "doctor-assignments-subject-department",
      subject.department || ""
    );
    subjectCell.append(name, department);

    const countCell = make("div", "doctor-assignments-count-cell");
    countCell.textContent = formatAssignmentCount(subject.assignmentCount);

    const chevronCell = make("div", "doctor-assignments-chevron-cell");
    const [chevronLight, chevronDark] = makeIconPair(
      "doctor-assignments-chevron-icon",
      "./Images/doctor/subjects-chevron-muted-light.svg",
      "./Images/doctor/subjects-chevron-muted-dark.svg",
      20
    );
    chevronCell.append(chevronLight, chevronDark);

    row.append(subjectCell, countCell, chevronCell);

    row.addEventListener("click", () => {
      window.location.href =
        "./doctor-assignments-subject.html?subject=" +
        encodeURIComponent(subject.enrolledSubjectId);
    });

    return row;
  }

  function makePageButton(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      "doctor-assignments-page-button doctor-assignments-page-button--" + iconName
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);

    const [light, dark] = makeIconPair(
      "doctor-assignments-chevron-icon",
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
        renderTable(visibleSubjects);
      })
    );

    const windowStart = Math.min(
      Math.max(currentPage - 1, 1),
      Math.max(pageCount - 2, 1)
    );
    const windowEnd = Math.min(windowStart + 2, pageCount);

    for (let page = windowStart; page <= windowEnd; page += 1) {
      const button = make("button", "doctor-assignments-page-button", page);
      button.type = "button";
      button.setAttribute("aria-label", "Page " + page);
      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }
      button.addEventListener("click", () => {
        currentPage = page;
        renderTable(visibleSubjects);
      });
      assignmentPagination.append(button);
    }

    assignmentPagination.append(
      makePageButton("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderTable(visibleSubjects);
      })
    );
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

  function renderTable(subjects) {
    if (subjects.length === 0) {
      if (allCounts.length === 0) {
        renderEmptyState();
      } else {
        renderNoMatches();
      }

      renderFooter(0, 0, 0);
      return;
    }

    const pageCount = Math.ceil(subjects.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageSubjects = subjects.slice(startIndex, startIndex + PAGE_SIZE);

    const table = make("div", "doctor-assignments-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", "Subjects with assignments");

    const tableHead = make("div", "doctor-assignments-table-head");
    tableHead.setAttribute("role", "row");
    ["SUBJECT", "ASSIGNMENTS", ""].forEach((label) => {
      const cell = make("div", "doctor-assignments-table-heading", label);
      cell.setAttribute("role", "columnheader");
      tableHead.append(cell);
    });

    const rows = make("div", "doctor-assignments-table-body");
    rows.setAttribute("role", "rowgroup");
    pageSubjects.forEach((subject) => {
      const row = renderSubjectRow(subject);
      row.setAttribute("role", "row");
      row.querySelectorAll(":scope > div").forEach((cell) => cell.setAttribute("role", "cell"));
      rows.append(row);
    });

    table.append(tableHead, rows);
    const scroll = make("div", "doctor-assignments-table-scroll");
    scroll.append(table);
    assignmentResults.replaceChildren(scroll);

    renderFooter(startIndex + 1, startIndex + pageSubjects.length, subjects.length);
    renderPagination(pageCount);
  }

  function applyFilters() {
    const searchTerm = normalize(assignmentSearch.value);

    visibleSubjects = allCounts
      .map((count) => {
        const enrolled = allEnrolled.find(
          (e) => String(e.subjectOwnerId) === String(count.enrolledSubjectId)
        );

        let department = "";
        if (enrolled && enrolled.departmentNames) {
          if (Array.isArray(enrolled.departmentNames)) {
            department = enrolled.departmentNames.filter(Boolean).join(", ");
          } else if (typeof enrolled.departmentNames === "string") {
            department = enrolled.departmentNames;
          }
        }

        return {
          enrolledSubjectId: count.enrolledSubjectId,
          subjectName: count.subjectName || (enrolled ? enrolled.name : "Subject"),
          department: department,
          assignmentCount: count.assignmentCount,
        };
      })
      .filter((subject) => {
        const matchesSearch =
          !searchTerm || normalize(subject.subjectName).includes(searchTerm);
        const matchesDepartment =
          selectedDepartment === null ||
          (subject.department &&
            subject.department
              .split(",")
              .map((d) => d.trim())
              .includes(selectedDepartment));
        return matchesSearch && matchesDepartment;
      });

    currentPage = 1;
    renderDepartmentFilters();
    renderTable(visibleSubjects);
  }

  async function loadInitialData() {
    setBusy(true);
    showNotice("");

    try {
      const [countsResult, enrolledResult] = await Promise.allSettled([
        doctorApi.listSubjectsWithAssignmentCounts(),
        doctorApi.listEnrolledSubjects(),
      ]);

      if (countsResult.status === "fulfilled") {
        allCounts = Array.isArray(countsResult.value) ? countsResult.value : [];
      } else {
        allCounts = [];
        throw countsResult.reason;
      }

      if (enrolledResult.status === "fulfilled") {
        allEnrolled = Array.isArray(enrolledResult.value) ? enrolledResult.value : [];
      } else {
        allEnrolled = [];
        throw enrolledResult.reason;
      }

      applyFilters();
    } catch (error) {
      const message = (error && error.description) || "Could not load subjects.";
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
    searchTimer = window.setTimeout(applyFilters, SEARCH_DELAY_MS);
  });

  loadInitialData();
})();