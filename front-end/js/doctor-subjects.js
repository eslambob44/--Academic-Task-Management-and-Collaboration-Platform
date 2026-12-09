// Doctor Subjects page. Uses doctorApi for all backend requests.

(function () {
  "use strict";

  const PAGE_SIZE = 5;
  const SEARCH_DELAY_MS = 300;

  const departmentFilters = document.getElementById("departmentFilters");
  const subjectSearch = document.getElementById("subjectSearch");
  const subjectsToolbar = document.querySelector(".doctor-subjects-toolbar");
  const subjectResults = document.getElementById("subjectResults");
  const subjectsFooter = document.getElementById("subjectsFooter");
  const subjectRange = document.getElementById("subjectRange");
  const subjectPagination = document.getElementById("subjectPagination");
  const subjectsNotice = document.getElementById("subjectsNotice");

  let allSubjects = [];
  let allDepartments = [];
  let departmentLoadError = "";
  let visibleSubjects = [];
  let selectedDepartmentId = null;
  let currentPage = 1;
  let searchTimer = null;
  let requestSequence = 0;
  const takingSubjectIds = new Set();
  const completedSubjectIds = new Set();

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

  function setBusy(busy) {
    subjectResults.setAttribute("aria-busy", String(busy));
  }

  function showNotice(message) {
    subjectsNotice.textContent = message || "";
    subjectsNotice.hidden = !message;
  }

  function normalizeName(value) {
    return String(value || "").trim();
  }

  function renderDepartmentFilters() {
    departmentFilters.replaceChildren();

    if (allSubjects.length === 0) {
      departmentFilters.hidden = true;
      subjectsToolbar.classList.add("doctor-subjects-toolbar--no-departments");
      return;
    }

    departmentFilters.hidden = false;
    subjectsToolbar.classList.remove("doctor-subjects-toolbar--no-departments");

    const allButton = makeFilterButton("All", selectedDepartmentId === null, null);
    departmentFilters.append(allButton);

    allDepartments.forEach((department) => {
      departmentFilters.append(
        makeFilterButton(
          department.name,
          String(selectedDepartmentId) === String(department.id),
          department.id,
        ),
      );
    });
  }

  function makeFilterButton(label, selected, departmentId) {
    const button = make(
      "button",
      `doctor-subjects-filter${selected ? " is-selected" : ""}`,
      label,
    );
    button.type = "button";
    button.setAttribute("aria-pressed", String(selected));
    button.addEventListener("click", () => {
      window.clearTimeout(searchTimer);
      selectedDepartmentId = departmentId;
      currentPage = 1;
      renderDepartmentFilters();
      loadFilteredSubjects();
    });
    return button;
  }

  function renderEmptyState(kind) {
    const isNoSubjects = kind === "no-subjects";
    const state = make(
      "div",
      `doctor-subjects-empty${isNoSubjects ? " doctor-subjects-empty--no-subjects" : ""}`,
    );
    const iconTile = make("div", "doctor-subjects-empty-icon-tile");
    const iconLight = make("img", "doctor-subjects-empty-icon doctor-subjects-empty-icon--light");
    const iconDark = make("img", "doctor-subjects-empty-icon doctor-subjects-empty-icon--dark");

    iconLight.src = isNoSubjects
      ? "./Images/doctor/subjects-empty-book-light.svg"
      : "./Images/doctor/subjects-search-light.svg";
    iconDark.src = isNoSubjects
      ? "./Images/doctor/subjects-empty-book-dark.svg"
      : "./Images/doctor/subjects-search-dark.svg";
    iconLight.alt = "";
    iconDark.alt = "";
    iconLight.width = 20;
    iconLight.height = 20;
    iconDark.width = 20;
    iconDark.height = 20;
    iconTile.append(iconLight, iconDark);

    const title = make(
      "h2",
      "doctor-subjects-empty-title",
      isNoSubjects ? "No subjects yet" : "No matching subjects",
    );
    const searchTerm = normalizeName(subjectSearch.value);
    const description = isNoSubjects
      ? "Subjects will show up here once the admin opens them for you."
      : searchTerm
        ? `No subjects match “${searchTerm}”. Check the spelling or try a different search.`
        : "No subjects match this department. Try a different filter or search.";
    const detail = make("p", "doctor-subjects-empty-description", description);

    state.append(iconTile, title, detail);
    subjectResults.replaceChildren(state);
    subjectResults.classList.toggle("doctor-subjects-results--no-subjects", isNoSubjects);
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

  function makeSubjectCell(subject) {
    const cell = make("div", "doctor-subjects-subject-cell");
    const initials = make("span", "doctor-subjects-initials", initialsOf(subject.name));
    const name = make("span", "doctor-subjects-subject-name", subject.name || "Subject");
    cell.append(initials, name);
    return cell;
  }

  function makeActionCell(subject) {
    const cell = make("div", "doctor-subjects-action-cell");
    const isDone = completedSubjectIds.has(subject.id);
    const isTaken = subject.status === "Chosen";
    const isClosed = subject.status === "Closed" || subject.isOpen === false;
    const button = make(
      "button",
      `doctor-subjects-action${isDone ? " doctor-subjects-action--done" : ""}`,
      isDone ? "Done" : isTaken ? "Taken" : "Choose",
    );
    button.type = "button";
    button.disabled = isDone || isTaken || isClosed || takingSubjectIds.has(subject.id);
    if (!button.disabled) {
      button.addEventListener("click", () => takeSubject(subject.id));
    }
    if (takingSubjectIds.has(subject.id)) {
      button.textContent = "Taking…";
    }
    cell.append(button);
    return cell;
  }

  function makeSubjectRow(subject) {
    const row = make("div", "doctor-subjects-row");
    const subjectCell = makeSubjectCell(subject);
    const departmentCell = make(
      "div",
      "doctor-subjects-department-cell",
      Array.isArray(subject.departmentNames) && subject.departmentNames.length
        ? subject.departmentNames.filter(Boolean).join(", ")
        : "—",
    );
    const statusText = subject.isOpen === false || subject.status === "Closed" ? "Closed" : "Open";
    const statusCell = make(
      "div",
      `doctor-subjects-status-cell doctor-subjects-status-cell--${statusText.toLowerCase()}`,
      statusText,
    );

    row.append(subjectCell, departmentCell, statusCell, makeActionCell(subject));
    return row;
  }

  function makeIconButton(label, iconName, disabled, onClick) {
    const button = make("button", `doctor-subjects-page-button doctor-subjects-page-button--${iconName}`);
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);

    const lightIcon = make("img", "doctor-subjects-page-icon doctor-subjects-page-icon--light");
    const darkIcon = make("img", "doctor-subjects-page-icon doctor-subjects-page-icon--dark");
    const chevronStyle = disabled ? "muted" : "active";
    lightIcon.src = `./Images/doctor/subjects-chevron-${chevronStyle}-light.svg`;
    darkIcon.src = `./Images/doctor/subjects-chevron-${chevronStyle}-dark.svg`;
    lightIcon.alt = "";
    darkIcon.alt = "";
    lightIcon.width = 20;
    lightIcon.height = 20;
    darkIcon.width = 20;
    darkIcon.height = 20;
    button.append(lightIcon, darkIcon);
    button.addEventListener("click", onClick);
    return button;
  }

  function renderPagination(pageCount) {
    subjectPagination.replaceChildren();
    subjectPagination.hidden = pageCount <= 1;
    if (pageCount <= 1) {
      return;
    }

    subjectPagination.append(
      makeIconButton("Previous page", "previous", currentPage === 1, () => {
        currentPage -= 1;
        renderSubjects(visibleSubjects);
      }),
    );

    for (let page = 1; page <= pageCount; page += 1) {
      const button = make("button", "doctor-subjects-page-button", page);
      button.type = "button";
      button.setAttribute("aria-label", `Page ${page}`);
      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }
      button.addEventListener("click", () => {
        currentPage = page;
        renderSubjects(visibleSubjects);
      });
      subjectPagination.append(button);
    }

    subjectPagination.append(
      makeIconButton("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderSubjects(visibleSubjects);
      }),
    );
  }

  function renderSubjects(subjects) {
    subjectResults.classList.remove("doctor-subjects-results--no-subjects");

    if (allSubjects.length === 0) {
      renderEmptyState("no-subjects");
      subjectFooterRange(0, 0, 0);
      return;
    }

    if (subjects.length === 0) {
      renderEmptyState("no-results");
      subjectFooterRange(0, 0, 0);
      return;
    }

    const pageCount = Math.ceil(subjects.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageSubjects = subjects.slice(startIndex, startIndex + PAGE_SIZE);

    const table = make("div", "doctor-subjects-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", "Subjects available to choose");

    const tableHead = make("div", "doctor-subjects-table-head");
    tableHead.setAttribute("role", "row");
    ["Subject", "Department", "Status", ""].forEach((label) => {
      const cell = make("div", "doctor-subjects-table-heading", label);
      cell.setAttribute("role", "columnheader");
      tableHead.append(cell);
    });

    const rows = make("div", "doctor-subjects-table-body");
    rows.setAttribute("role", "rowgroup");
    pageSubjects.forEach((subject) => {
      const row = makeSubjectRow(subject);
      row.setAttribute("role", "row");
      row.querySelectorAll(":scope > div").forEach((cell) => cell.setAttribute("role", "cell"));
      rows.append(row);
    });

    table.append(tableHead, rows);
    const scroll = make("div", "doctor-subjects-table-scroll");
    scroll.append(table);
    subjectResults.replaceChildren(scroll);
    subjectFooterRange(startIndex + 1, startIndex + pageSubjects.length, subjects.length);
    renderPagination(pageCount);
  }

  function subjectFooterRange(start, end, total) {
    subjectsFooter.hidden = false;
    subjectRange.textContent = total === 0
      ? "Showing 0 of 0"
      : `Showing ${start}-${end} of ${total}`;
    if (total === 0) {
      subjectPagination.replaceChildren();
      subjectPagination.hidden = true;
    }
  }

  async function takeSubject(subjectId) {
    if (takingSubjectIds.has(subjectId)) {
      return;
    }

    takingSubjectIds.add(subjectId);
    showNotice("");
    renderSubjects(visibleSubjects);

    try {
      const updatedSubject = await doctorApi.takeSubject(subjectId);
      if (updatedSubject && updatedSubject.id !== undefined) {
        allSubjects = allSubjects.map((subject) =>
          subject.id === updatedSubject.id ? { ...subject, ...updatedSubject } : subject,
        );
        visibleSubjects = visibleSubjects.map((subject) =>
          subject.id === updatedSubject.id ? { ...subject, ...updatedSubject } : subject,
        );
      } else {
        allSubjects = allSubjects.map((subject) =>
          subject.id === subjectId ? { ...subject, status: "Chosen" } : subject,
        );
        visibleSubjects = visibleSubjects.map((subject) =>
          subject.id === subjectId ? { ...subject, status: "Chosen" } : subject,
        );
      }
      completedSubjectIds.add(subjectId);
      renderSubjects(visibleSubjects);
    } catch (error) {
      const message = (error && error.description) || "Could not take this subject. Please try again.";
      showNotice(message);
      if (error && error.errorCode === "SubjectNotAvailable") {
        await loadFilteredSubjects();
        showNotice(message);
      }
    } finally {
      takingSubjectIds.delete(subjectId);
      renderSubjects(visibleSubjects);
    }
  }

  async function loadFilteredSubjects() {
    const sequence = ++requestSequence;
    const filters = {
      name: normalizeName(subjectSearch.value),
      departmentId: selectedDepartmentId,
    };

    setBusy(true);
    try {
      const response = await doctorApi.listSubjects(filters);
      if (sequence !== requestSequence) {
        return;
      }
      visibleSubjects = Array.isArray(response) ? response : [];
      currentPage = 1;
      showNotice(departmentLoadError);
      renderSubjects(visibleSubjects);
    } catch (error) {
      if (sequence !== requestSequence) {
        return;
      }
      showNotice((error && error.description) || "Could not load subjects.");
      subjectResults.replaceChildren();
      subjectsFooter.hidden = true;
    } finally {
      if (sequence === requestSequence) {
        setBusy(false);
      }
    }
  }

  async function loadInitialSubjects() {
    setBusy(true);
    const [subjectsResult, departmentsResult] = await Promise.allSettled([
      doctorApi.listSubjects(),
      departmentsApi.getAll(),
    ]);

    if (subjectsResult.status === "fulfilled") {
      allSubjects = Array.isArray(subjectsResult.value) ? subjectsResult.value : [];
      visibleSubjects = allSubjects.slice();
    } else {
      allSubjects = [];
      visibleSubjects = [];
      showNotice(
        (subjectsResult.reason && subjectsResult.reason.description) || "Could not load subjects.",
      );
      subjectResults.replaceChildren();
      subjectsFooter.hidden = true;
    }

    if (departmentsResult.status === "fulfilled") {
      allDepartments = Array.isArray(departmentsResult.value) ? departmentsResult.value : [];
      departmentLoadError = "";
    } else {
      allDepartments = [];
      departmentLoadError =
        (departmentsResult.reason && departmentsResult.reason.description) ||
        "Could not load the department list.";
    }

    renderDepartmentFilters();
    if (subjectsResult.status === "fulfilled") {
      showNotice(departmentLoadError);
      renderSubjects(visibleSubjects);
    }
    setBusy(false);
  }

  subjectSearch.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(loadFilteredSubjects, SEARCH_DELAY_MS);
  });

  loadInitialSubjects();
})();
