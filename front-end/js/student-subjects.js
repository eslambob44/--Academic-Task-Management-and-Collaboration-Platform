// Student Subjects page. Uses studentApi and departmentsApi for all backend
// requests. Partitions subjects locally by status (no `status` query param).
//
// Body role: student. Protected by js/role-guard.js.

(function () {
  "use strict";

  const PAGE_SIZE = 15;
  const SEARCH_DELAY_MS = 300;

  // Elements
  const departmentSelect = document.getElementById("departmentSelect");
  const subjectSearch = document.getElementById("subjectSearch");
  const subjectResults = document.getElementById("subjectResults");
  const subjectsFooter = document.getElementById("subjectsFooter");
  const subjectRange = document.getElementById("subjectRange");
  const subjectPagination = document.getElementById("subjectPagination");
  const subjectsNotice = document.getElementById("subjectsNotice");

  const tabButtons = document.querySelectorAll(".student-subjects-tab");

  // State
  let allDepartments = [];
  let allSubjects = [];
  let visibleSubjects = [];
  let selectedDepartmentId = null;
  let currentTab = "available";
  let currentPage = 1;
  let searchTimer = null;
  let requestSequence = 0;

  let doctorPopover = null;
  let departmentDropdown = null;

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

  function showNotice(message, type) {
    subjectsNotice.textContent = message || "";
    subjectsNotice.className = "student-subjects-notice" +
      (type === "success" ? " student-subjects-notice--success" : "");
    subjectsNotice.hidden = !message;
  }

  function normalizeName(value) {
    return String(value || "").trim();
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

  // The department subtitle under a subject name: "All departments" when the
  // subject belongs to every department in the list, otherwise the names
  // joined with " - ".
  function departmentSubtitle(departmentNames) {
    const names = Array.isArray(departmentNames) ? departmentNames : [];
    if (names.length === allDepartments.length && allDepartments.length > 0) {
      return "All departments";
    }
    return names.filter(Boolean).length ? names.join(" - ") : "\u2014";
  }

  // --- Department dropdown -----------------------------------------------

  function renderDepartmentDropdown() {
    if (!departmentDropdown) {
      departmentDropdown = make("div", "student-subjects-department-dropdown");
      departmentDropdown.hidden = true;
      departmentSelect.parentElement.append(departmentDropdown);
    }

    departmentDropdown.replaceChildren();

    const allOption = make("button", `student-subjects-department-option${selectedDepartmentId === null ? " is-selected" : ""}`, "All departments");
    allOption.type = "button";
    allOption.addEventListener("click", (event) => {
      event.stopPropagation();
      selectDepartment(null);
      closeDepartmentDropdown();
    });
    departmentDropdown.append(allOption);

    allDepartments.forEach((department) => {
      const id = department.id;
      const name = department.name;
      const option = make(
        "button",
        `student-subjects-department-option${String(selectedDepartmentId) === String(id) ? " is-selected" : ""}`,
        name,
      );
      option.type = "button";
      option.addEventListener("click", (event) => {
        event.stopPropagation();
        selectDepartment(id);
        closeDepartmentDropdown();
      });
      departmentDropdown.append(option);
    });
  }

  function openDepartmentDropdown() {
    if (!departmentDropdown) {
      renderDepartmentDropdown();
    }
    departmentDropdown.hidden = false;
    departmentSelect.setAttribute("aria-expanded", "true");
  }

  function closeDepartmentDropdown() {
    if (departmentDropdown) {
      departmentDropdown.hidden = true;
    }
    departmentSelect.setAttribute("aria-expanded", "false");
  }

  function selectDepartment(departmentId) {
    selectedDepartmentId = departmentId;
    currentPage = 1;
    const name = departmentId === null ? "All departments" :
      (allDepartments.find((d) => d.id === departmentId) || {}).name || "All departments";
    departmentSelect.textContent = name;
    renderDepartmentDropdown();
    loadSubjects();
  }

  // --- Tabs --------------------------------------------------------------

  function setActiveTab(tab) {
    currentTab = tab;
    currentPage = 1;

    tabButtons.forEach((button) => {
      const isActive = button.dataset.tab === tab;
      button.setAttribute("aria-selected", String(isActive));
      if (isActive) {
        button.classList.add("is-active");
      } else {
        button.classList.remove("is-active");
      }
    });

    render();
  }

  // --- Data --------------------------------------------------------------

  async function loadSubjects() {
    const sequence = ++requestSequence;
    setBusy(true);
    try {
      const response = await studentApi.listEnrolledSubjects({
        name: normalizeName(subjectSearch.value),
        departmentIds: selectedDepartmentId ? [selectedDepartmentId] : undefined,
      });
      if (sequence !== requestSequence) {
        return;
      }
      allSubjects = Array.isArray(response) ? response : [];
      currentPage = 1;
      showNotice("");
      render();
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

  function partitionByStatus() {
    const notJoined = allSubjects.filter((s) => s.status === "not joined yet");
    const requested = allSubjects.filter((s) => s.status === "requested");
    const joined = allSubjects.filter((s) => s.status === "joined");

    switch (currentTab) {
      case "available":
        return [...notJoined, ...requested];
      case "joined":
        return joined;
      case "requested":
        return requested;
      default:
        return allSubjects;
    }
  }

  // --- Rendering ---------------------------------------------------------

  function render() {
    closeDoctorPopover();
    closeDepartmentDropdown();

    visibleSubjects = partitionByStatus();

    if (visibleSubjects.length === 0) {
      const emptyKind = currentTab === "joined" ? "no-joined" :
        currentTab === "requested" ? "no-requested" : "no-subjects";
      renderEmptyState(emptyKind);
      subjectFooterRange(0, 0, 0);
      return;
    }

    subjectResults.classList.remove("student-subjects-results--empty");

    const pageCount = Math.ceil(visibleSubjects.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageSubjects = visibleSubjects.slice(startIndex, startIndex + PAGE_SIZE);

    const table = make("div", "student-subjects-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", "Subjects");

    const tableHead = make("div", "student-subjects-table-head");
    tableHead.setAttribute("role", "row");
    ["Subject", "Doctor", "TA", ""].forEach((label) => {
      const cell = make("div", "student-subjects-table-heading", label);
      cell.setAttribute("role", "columnheader");
      tableHead.append(cell);
    });

    const rows = make("div", "student-subjects-table-body");
    rows.setAttribute("role", "rowgroup");
    pageSubjects.forEach((subject) => {
      const row = makeSubjectRow(subject);
      row.setAttribute("role", "row");
      row.querySelectorAll(":scope > div").forEach((cell) => cell.setAttribute("role", "cell"));
      rows.append(row);
    });

    table.append(tableHead, rows);
    const scroll = make("div", "student-subjects-table-scroll");
    scroll.append(table);
    subjectResults.replaceChildren(scroll);

    subjectFooterRange(startIndex + 1, startIndex + pageSubjects.length, visibleSubjects.length);
    renderPagination(pageCount);
  }

  function makeSubjectRow(subject) {
    const row = make("div", "student-subjects-row");

    const subjectCell = make("div", "student-subjects-subject-cell");
    const initials = make("span", "student-subjects-initials", initialsOf(subject.subjectName));
    const textWrapper = make("div", "student-subjects-subject-text");
    const name = make("span", "student-subjects-subject-name", subject.subjectName || "Subject");
    const meta = make("span", "student-subjects-subject-meta", departmentSubtitle(subject.departmentNames));
    textWrapper.append(name, meta);
    subjectCell.append(initials, textWrapper);

    const doctorsCell = make("div", "student-subjects-doctors-cell");
    doctorsCell.append(makeDoctorCell(subject));

    const tasCell = make("div", "student-subjects-tas-cell");
    const taNames = Array.isArray(subject.taNames) ? subject.taNames : [];
    tasCell.textContent = taNames.length ? taNames.join(" - ") : "\u2014";

    const actionCell = make("div", "student-subjects-action-cell");
    actionCell.append(makeActionCell(subject));

    row.append(subjectCell, doctorsCell, tasCell, actionCell);
    return row;
  }

  function makeDoctorCell(subject) {
    const container = make("div", "student-subjects-doctor-cell-wrapper");
    const doctorNames = Array.isArray(subject.doctorNames) ? subject.doctorNames : [];

    const showNames = doctorNames.slice(0, 2);
    const remainder = doctorNames.length - 2;

    const namesText = make("span", "student-subjects-doctor-names", showNames.join(" - "));
    container.append(namesText);

    if (remainder > 0) {
      const pill = make("button", "student-subjects-doctor-pill", `+${remainder}`);
      pill.type = "button";
      pill.setAttribute("aria-label", `Show all ${doctorNames.length} doctors`);
      pill.setAttribute("aria-haspopup", "true");
      pill.setAttribute("aria-expanded", "false");
      pill.addEventListener("click", (event) => {
        event.stopPropagation();
        toggleDoctorPopover(pill, doctorNames);
      });
      container.append(pill);
    }

    return container;
  }

  function makeActionCell(subject) {
    const status = subject.status;

    if (currentTab === "available" && status === "not joined yet") {
      const button = make("button", "student-subjects-request-btn", "Request to join");
      button.type = "button";
      button.addEventListener("click", () => requestToJoin(subject.enrolledSubjectId));
      return button;
    }

    if (currentTab === "available" && status === "requested") {
      return make("span", "student-subjects-requested student-subjects-requested--full", "Requested");
    }

    if (currentTab === "joined" && status === "joined") {
      return make("span", "student-subjects-joined", "Joined");
    }

    if (currentTab === "requested" && status === "requested") {
      return make("span", "student-subjects-requested", "Requested");
    }

    return make("span");
  }

  async function requestToJoin(enrolledSubjectId) {
    try {
      await studentApi.requestToJoin(enrolledSubjectId);

      // Flip that row to requested and re-render.
      const subject = allSubjects.find((s) => s.enrolledSubjectId === enrolledSubjectId);
      if (subject) {
        subject.status = "requested";
      }
      showNotice("Request to join sent successfully.", "success");
      render();
    } catch (error) {
      showNotice((error && error.description) || "Could not send the request. Please try again.");
    }
  }

  function toggleDoctorPopover(anchor, doctorNames) {
    if (anchor.getAttribute("aria-expanded") === "true") {
      closeDoctorPopover();
      return;
    }

    closeDoctorPopover();

    doctorPopover = make("div", "student-subjects-doctor-popover");
    doctorPopover.style.position = "fixed";
    doctorPopover.hidden = true;

    const heading = make("p", "popover-name", `Doctors (${doctorNames.length})`);

    const list = make("ul");
    doctorNames.forEach((name) => {
      const item = make("li", null, name);
      list.append(item);
    });

    doctorPopover.append(heading, list);

    const rect = anchor.getBoundingClientRect();
    doctorPopover.style.top = `${rect.bottom + 8}px`;
    doctorPopover.style.left = `${rect.left}px`;

    document.body.append(doctorPopover);
    doctorPopover.hidden = false;
    anchor.setAttribute("aria-expanded", "true");
  }

  function closeDoctorPopover() {
    if (doctorPopover) {
      doctorPopover.remove();
      doctorPopover = null;
    }
    document.querySelectorAll(".student-subjects-doctor-pill[aria-expanded=\"true\"]").forEach((el) => {
      el.setAttribute("aria-expanded", "false");
    });
  }

  function renderEmptyState(kind) {
    subjectResults.classList.add("student-subjects-results--empty");

    const state = make("div", "student-subjects-empty");
    const iconTile = make("div", "student-subjects-empty-icon-tile");
    const iconLight = make("img", "student-subjects-empty-icon student-subjects-empty-icon--light");
    const iconDark = make("img", "student-subjects-empty-icon student-subjects-empty-icon--dark");

    let title = "";
    let description = "";

    if (kind === "no-joined") {
      iconLight.src = "./Images/student/subjects-empty-book-light.svg";
      iconDark.src = "./Images/student/subjects-empty-book-dark.svg";
      title = "No joined subjects yet";
      description = "Subjects you join will show up here. Request to join the ones you want from the Available tab.";
    } else if (kind === "no-requested") {
      iconLight.src = "./Images/student/subjects-empty-clock-light.svg";
      iconDark.src = "./Images/student/subjects-empty-clock-dark.svg";
      title = "No requested subjects yet";
      description = "When you request to join a subject, it will stay here until the doctor accepts your request.";
    } else {
      iconLight.src = "./Images/student/subjects-search-light.svg";
      iconDark.src = "./Images/student/subjects-search-dark.svg";
      title = "No subjects found";
      description = "Try a different department or search term.";
    }

    iconLight.alt = "";
    iconDark.alt = "";
    iconLight.width = 20;
    iconLight.height = 20;
    iconDark.width = 20;
    iconDark.height = 20;
    iconTile.append(iconLight, iconDark);

    const titleEl = make("h2", "student-subjects-empty-title", title);
    const descriptionEl = make("p", "student-subjects-empty-description", description);

    state.append(iconTile, titleEl, descriptionEl);
    subjectResults.replaceChildren(state);
  }

  function renderPagination(pageCount) {
    subjectPagination.replaceChildren();
    subjectPagination.hidden = pageCount <= 1;
    if (pageCount <= 1) {
      return;
    }

    subjectPagination.append(makePageButton("Previous page", "previous", currentPage === 1, () => {
      currentPage -= 1;
      render();
    }));

    for (let page = 1; page <= pageCount; page += 1) {
      const button = make("button", "student-subjects-page-button", page);
      button.type = "button";
      button.setAttribute("aria-label", `Page ${page}`);
      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }
      button.addEventListener("click", () => {
        currentPage = page;
        render();
      });
      subjectPagination.append(button);
    }

    subjectPagination.append(makePageButton("Next page", "next", currentPage === pageCount, () => {
      currentPage += 1;
      render();
    }));
  }

  function makePageButton(label, classSuffix, disabled, onClick) {
    const button = make("button", `student-subjects-page-button student-subjects-page-button--${classSuffix}`);
    button.type = "button";
    button.setAttribute("aria-label", label);
    button.disabled = disabled;
    if (disabled) {
      button.setAttribute("aria-disabled", "true");
    }
    const iconLight = make("img", "student-subjects-page-icon student-subjects-page-icon--light");
    const iconDark = make("img", "student-subjects-page-icon student-subjects-page-icon--dark");
    iconLight.src = "./Images/student/subjects-chevron-light.svg";
    iconDark.src = "./Images/student/subjects-chevron-dark.svg";
    iconLight.alt = "";
    iconDark.alt = "";
    iconLight.width = 20;
    iconLight.height = 20;
    iconDark.width = 20;
    iconDark.height = 20;
    button.append(iconLight, iconDark);
    button.addEventListener("click", onClick);
    return button;
  }

  function subjectFooterRange(start, end, total) {
    subjectsFooter.hidden = total === 0;
    subjectRange.textContent = total === 0
      ? "Showing 0 of 0"
      : `Showing ${start}\u2013${end} of ${total}`;
    if (total === 0) {
      subjectPagination.replaceChildren();
      subjectPagination.hidden = true;
    }
  }

  // --- Events ------------------------------------------------------------

  subjectSearch.addEventListener("input", () => {
    window.clearTimeout(searchTimer);
    searchTimer = window.setTimeout(loadSubjects, SEARCH_DELAY_MS);
  });

  departmentSelect.addEventListener("click", () => {
    if (departmentDropdown && !departmentDropdown.hidden) {
      closeDepartmentDropdown();
    } else {
      openDepartmentDropdown();
    }
  });

  tabButtons.forEach((button) => {
    button.addEventListener("click", () => {
      setActiveTab(button.dataset.tab);
    });
    button.addEventListener("keydown", (event) => {
      if (event.key === "ArrowRight" || event.key === "ArrowLeft") {
        event.preventDefault();
        const index = Array.from(tabButtons).indexOf(button);
        const step = event.key === "ArrowRight" ? 1 : -1;
        const nextIndex = (index + step + tabButtons.length) % tabButtons.length;
        tabButtons[nextIndex].focus();
        setActiveTab(tabButtons[nextIndex].dataset.tab);
      }
    });
  });

  document.addEventListener("click", (event) => {
    if (!(event.target instanceof Element)) {
      return;
    }
    if (!event.target.closest("#departmentSelect") && !event.target.closest(".student-subjects-department-dropdown")) {
      closeDepartmentDropdown();
    }
    if (!event.target.closest(".student-subjects-doctor-cell-wrapper")) {
      closeDoctorPopover();
    }
  });

  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      closeDoctorPopover();
      closeDepartmentDropdown();
    }
  });

  // Initialize
  (async function init() {
    setBusy(true);
    try {
      const departmentsResult = await departmentsApi.getAll();
      allDepartments = Array.isArray(departmentsResult) ? departmentsResult : [];
      renderDepartmentDropdown();
      departmentSelect.textContent = "All departments";
      loadSubjects();
    } catch (error) {
      allDepartments = [];
      renderDepartmentDropdown();
      showNotice((error && error.description) || "Could not load departments.");
      loadSubjects();
    }
  })();
})();
