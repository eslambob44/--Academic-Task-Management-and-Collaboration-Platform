// Doctor Students page. Uses doctorApi for all backend requests.

(function () {
  "use strict";

  const PAGE_SIZE = 5;

  // Placeholder: the backend exposes no enrollment date yet, so every accepted
  // row shows the same fixed date until an API field exists.
  const FIXED_ACCEPTED_DATE = "Nov 21, 2026";

  const studentTabs = document.getElementById("studentTabs");
  const acceptAllButton = document.getElementById("acceptAllButton");
  const subjectFilter = document.getElementById("subjectFilter");
  const subjectFilterButton = document.getElementById("subjectFilterButton");
  const subjectFilterLabel = document.getElementById("subjectFilterLabel");
  const subjectMenu = document.getElementById("subjectMenu");
  const studentSearch = document.getElementById("studentSearch");
  const studentsNotice = document.getElementById("studentsNotice");
  const studentResults = document.getElementById("studentResults");
  const studentsFooter = document.getElementById("studentsFooter");
  const studentRange = document.getElementById("studentRange");
  const studentPagination = document.getElementById("studentPagination");

  const AVATAR_TONES = ["blue", "teal", "purple", "red", "orange", "cyan"];

  let activeTab = "pending";
  let subjectFilterId = null;
  let currentPage = 1;
  let enrolledSubjects = [];
  let pendingRequests = [];
  let acceptedStudents = [];
  let loadSequence = 0;
  const subjectMap = new Map();
  const busyEnrollmentIds = new Set();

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

  function makeIcon(className, src, size) {
    const icon = make("img", className);
    icon.src = src;
    icon.alt = "";
    icon.width = size;
    icon.height = size;
    return icon;
  }

  function makeIconPair(prefix, lightSrc, darkSrc, size) {
    return [
      makeIcon(`${prefix}--light`, lightSrc, size),
      makeIcon(`${prefix}--dark`, darkSrc, size),
    ];
  }

  function setBusy(busy) {
    studentResults.setAttribute("aria-busy", String(busy));
  }

  function showNotice(message, isError) {
    studentsNotice.textContent = message || "";
    studentsNotice.hidden = !message;
    studentsNotice.classList.toggle("doctor-students-notice--info", Boolean(message) && isError === false);
  }

  function normalize(value) {
    return String(value || "").trim();
  }

  function subjectNameOf(row) {
    const direct = row.subjectName || (row.subject && row.subject.name);
    const mapped = subjectMap.get(String(row.subjectId));
    return direct || (mapped && mapped.name) || "Subject";
  }

  function sourceRows() {
    return activeTab === "pending" ? pendingRequests : acceptedStudents;
  }

  function matchesSubject(row) {
    return subjectFilterId === null || String(row.subjectId) === String(subjectFilterId);
  }

  function matchesSearch(row) {
    const term = normalize(studentSearch.value).toLocaleLowerCase();
    if (!term) {
      return true;
    }
    const name = normalize(row.name).toLocaleLowerCase();
    const cardId = normalize(row.studentCardId).toLocaleLowerCase();
    return name.includes(term) || cardId.includes(term);
  }

  function filteredRows() {
    return sourceRows().filter((row) => matchesSubject(row) && matchesSearch(row));
  }

  function pendingForSubject() {
    return pendingRequests.filter(matchesSubject);
  }

  function visiblePending() {
    return pendingRequests.filter((row) => matchesSubject(row) && matchesSearch(row));
  }

  function initialsOf(name) {
    return normalize(name)
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part.charAt(0).toUpperCase())
      .join("");
  }

  function toneOf(row, index) {
    const key = normalize(row.studentCardId) || normalize(row.name) || String(index);
    let sum = 0;
    for (let i = 0; i < key.length; i += 1) {
      sum += key.charCodeAt(i);
    }
    return AVATAR_TONES[sum % AVATAR_TONES.length];
  }

  function renderTabs() {
    studentTabs.replaceChildren();

    const tabs = [
      { id: "pending", label: `Pending requests (${pendingForSubject().length})` },
      { id: "accepted", label: "Accepted" },
    ];

    tabs.forEach((tab) => {
      const selected = activeTab === tab.id;
      const button = make(
        "button",
        `doctor-students-tab${selected ? " is-selected" : ""}`,
        tab.label,
      );
      button.type = "button";
      button.setAttribute("aria-pressed", String(selected));
      button.addEventListener("click", () => {
        activeTab = tab.id;
        currentPage = 1;
        showNotice("");
        renderAll();
      });
      studentTabs.append(button);
    });
  }

  function renderSubjectMenu() {
    subjectMenu.replaceChildren();

    const options = [{ id: null, label: "All subjects" }].concat(
      enrolledSubjects.map((subject) => ({
        id: subject.subjectId,
        label: subject.name || "Subject",
      })),
    );

    options.forEach((option) => {
      const selected =
        option.id === null ? subjectFilterId === null : String(option.id) === String(subjectFilterId);
      const button = make("button", "doctor-students-subject-option", option.label);
      button.type = "button";
      button.setAttribute("role", "menuitemradio");
      button.setAttribute("aria-checked", String(selected));
      button.addEventListener("click", () => {
        subjectFilterId = option.id;
        currentPage = 1;
        closeSubjectMenu();
        renderAll();
      });
      subjectMenu.append(button);
    });
  }

  function closeSubjectMenu() {
    subjectMenu.hidden = true;
    subjectFilterButton.setAttribute("aria-expanded", "false");
  }

  function renderHeading() {
    const rows = activeTab === "pending" ? visiblePending() : [];
    const showAcceptAll = activeTab === "pending" && rows.length > 0;
    acceptAllButton.hidden = !showAcceptAll;
    acceptAllButton.textContent = `Accept all (${rows.length})`;
  }

  function renderSubjectFilterLabel() {
    if (subjectFilterId === null) {
      subjectFilterLabel.textContent = "All subjects";
      return;
    }
    const subject = subjectMap.get(String(subjectFilterId));
    subjectFilterLabel.textContent = (subject && subject.name) || "Subject";
  }

  function makeStudentCell(row, index) {
    const cell = make("div", "doctor-students-student-cell");
    const avatar = make(
      "span",
      `doctor-students-avatar doctor-students-avatar--${toneOf(row, index)}`,
      initialsOf(row.name),
    );
    const name = make("span", "doctor-students-student-name", row.name || "Student");
    cell.append(avatar, name);
    return cell;
  }

  function makeSubjectCell(row) {
    const cell = make("div", "doctor-students-subject-cell");
    const chip = make("span", "doctor-students-subject-chip", subjectNameOf(row));
    cell.append(chip);
    return cell;
  }

  function makePendingActions(row) {
    const cell = make("div", "doctor-students-actions-cell");
    const busy = busyEnrollmentIds.has(String(row.enrollmentId));

    const reject = make("button", "doctor-students-action doctor-students-action--reject", "Reject");
    reject.type = "button";
    reject.disabled = busy;
    reject.addEventListener("click", () => handleDecision(row, "reject"));

    const accept = make("button", "doctor-students-action doctor-students-action--accept", "Accept");
    accept.type = "button";
    accept.disabled = busy;
    accept.addEventListener("click", () => handleDecision(row, "accept"));

    cell.append(reject, accept);
    return cell;
  }

  function makeAcceptedActions() {
    const cell = make(
      "div",
      "doctor-students-actions-cell doctor-students-actions-cell--accepted",
    );
    const date = make("span", "doctor-students-accepted-date", FIXED_ACCEPTED_DATE);
    const pill = make("span", "doctor-students-accepted-pill");
    const [dotLight, dotDark] = makeIconPair(
      "doctor-students-accepted-dot",
      "./Images/doctor/students-accepted-dot-light.svg",
      "./Images/doctor/students-accepted-dot-dark.svg",
      6,
    );
    const label = make("span", "doctor-students-accepted-label", "Accepted");
    pill.append(dotLight, dotDark, label);
    cell.append(date, pill);
    return cell;
  }

  function makeRow(row, index) {
    const isPending = activeTab === "pending";
    const rowElement = make("div", "doctor-students-row");
    rowElement.setAttribute("role", "row");

    const cells = [
      makeStudentCell(row, index),
      make("div", "doctor-students-id-cell", row.studentCardId || "—"),
      makeSubjectCell(row),
      isPending ? makePendingActions(row) : makeAcceptedActions(),
    ];

    cells.forEach((cell) => cell.setAttribute("role", "cell"));
    rowElement.append.apply(rowElement, cells);
    return rowElement;
  }

  function makePageIcon(label, iconName, disabled, onClick) {
    const button = make(
      "button",
      `doctor-students-page-button doctor-students-page-button--${iconName}`,
    );
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);

    const chevronStyle = disabled ? "muted" : "active";
    const [light, dark] = makeIconPair(
      "doctor-students-icon",
      `./Images/doctor/subjects-chevron-${chevronStyle}-light.svg`,
      `./Images/doctor/subjects-chevron-${chevronStyle}-dark.svg`,
      20,
    );
    button.append(light, dark);
    button.addEventListener("click", onClick);
    return button;
  }

  function renderPagination(pageCount) {
    studentPagination.replaceChildren();
    studentPagination.hidden = pageCount <= 1;
    if (pageCount <= 1) {
      return;
    }

    studentPagination.append(
      makePageIcon("Previous page", "previous", currentPage === 1, () => {
        currentPage -= 1;
        renderAll();
      }),
    );

    for (let page = 1; page <= pageCount; page += 1) {
      const button = make("button", "doctor-students-page-button", page);
      button.type = "button";
      button.setAttribute("aria-label", `Page ${page}`);
      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }
      button.addEventListener("click", () => {
        currentPage = page;
        renderAll();
      });
      studentPagination.append(button);
    }

    studentPagination.append(
      makePageIcon("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderAll();
      }),
    );
  }

  function renderFooter(start, end, total) {
    studentsFooter.hidden = false;
    studentRange.textContent = total === 0 ? "Showing 0 of 0" : `Showing ${start}-${end} of ${total}`;
    if (total === 0) {
      studentPagination.replaceChildren();
      studentPagination.hidden = true;
    }
  }

  function renderEmptyState(kind) {
    const isNoResults = kind === "no-results";
    const isPending = activeTab === "pending";
    const state = make("div", "doctor-students-empty");
    const iconTile = make("div", "doctor-students-empty-icon-tile");

    let lightSrc = "./Images/doctor/students-empty-pending-light.svg";
    let darkSrc = "./Images/doctor/students-empty-pending-dark.svg";

    if (isNoResults) {
      lightSrc = "./Images/doctor/subjects-search-light.svg";
      darkSrc = "./Images/doctor/subjects-search-dark.svg";
    } else if (!isPending) {
      lightSrc = "./Images/doctor/students-empty-accepted-light.svg";
      darkSrc = "./Images/doctor/students-empty-accepted-dark.svg";
    }

    iconTile.append.apply(iconTile, makeIconPair("doctor-students-icon", lightSrc, darkSrc, 20));

    let title;
    let description;

    if (isNoResults) {
      const term = normalize(studentSearch.value);
      title = isPending ? "No matching requests" : "No matching students";
      description = isPending
        ? `No pending requests match “${term}”. Check the spelling or try a different name or Student ID.`
        : `No accepted students match “${term}”. Check the spelling or try a different name or Student ID.`;
    } else if (isPending) {
      title = "No pending requests";
      description = "Students who ask to join your subjects will appear here.";
    } else {
      title = "No accepted students yet";
      description = "Students you accept will appear here.";
    }

    state.append(
      iconTile,
      make("h2", "doctor-students-empty-title", title),
      make("p", "doctor-students-empty-description", description),
    );
    studentResults.replaceChildren(state);
  }

  function renderTable(rows) {
    const pageCount = Math.ceil(rows.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageRows = rows.slice(startIndex, startIndex + PAGE_SIZE);

    const table = make("div", "doctor-students-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", activeTab === "pending" ? "Pending students" : "Accepted students");

    const head = make("div", "doctor-students-table-head");
    head.setAttribute("role", "row");
    ["Student (full name)", "Student ID", "Subject"].forEach((label) => {
      const column = make("div", "doctor-students-table-heading", label);
      column.setAttribute("role", "columnheader");
      head.append(column);
    });

    const actionsHeading = make("div", "doctor-students-table-heading");
    actionsHeading.setAttribute("role", "columnheader");
    actionsHeading.append(make("span", "visually-hidden", "Actions"));
    head.append(actionsHeading);

    const body = make("div", "doctor-students-table-body");
    body.setAttribute("role", "rowgroup");
    pageRows.forEach((row, index) => body.append(makeRow(row, startIndex + index)));

    table.append(head, body);

    const scroll = make("div", "doctor-students-table-scroll");
    scroll.append(table);
    studentResults.replaceChildren(scroll);

    renderFooter(startIndex + 1, startIndex + pageRows.length, rows.length);
    renderPagination(pageCount);
  }

  function renderAll() {
    renderTabs();
    renderSubjectFilterLabel();
    renderHeading();

    const rows = filteredRows();
    if (rows.length === 0) {
      renderEmptyState(sourceRows().length === 0 ? activeTab : "no-results");
      renderFooter(0, 0, 0);
      return;
    }

    renderTable(rows);
  }

  async function handleDecision(row, action) {
    const key = String(row.enrollmentId);
    if (busyEnrollmentIds.has(key)) {
      return;
    }

    busyEnrollmentIds.add(key);
    showNotice("");
    renderAll();

    try {
      if (action === "accept") {
        await doctorApi.acceptRequest(row.enrollmentId);
      } else {
        await doctorApi.rejectRequest(row.enrollmentId);
      }
      await loadData();
    } catch (error) {
      const fallback = action === "accept"
        ? "Could not accept this request. Please try again."
        : "Could not reject this request. Please try again.";
      showNotice((error && error.description) || fallback);
    } finally {
      busyEnrollmentIds.delete(key);
      renderAll();
    }
  }

  async function loadData() {
    const sequence = ++loadSequence;
    setBusy(true);

    const results = await Promise.allSettled([
      doctorApi.listEnrolledSubjects(),
      doctorApi.listPendingRequests(),
      doctorApi.listAcceptedStudents(),
    ]);

    if (sequence !== loadSequence) {
      return;
    }

    const errors = [];

    if (results[0].status === "fulfilled") {
      enrolledSubjects = Array.isArray(results[0].value) ? results[0].value : [];
    } else {
      enrolledSubjects = [];
      errors.push(results[0].reason);
    }

    if (results[1].status === "fulfilled") {
      pendingRequests = Array.isArray(results[1].value) ? results[1].value : [];
    } else {
      pendingRequests = [];
      errors.push(results[1].reason);
    }

    if (results[2].status === "fulfilled") {
      acceptedStudents = Array.isArray(results[2].value) ? results[2].value : [];
    } else {
      acceptedStudents = [];
      errors.push(results[2].reason);
    }

    subjectMap.clear();
    enrolledSubjects.forEach((subject) => {
      subjectMap.set(String(subject.subjectId), subject);
    });

    renderSubjectMenu();
    renderAll();

    if (errors.length > 0) {
      const first = errors[0];
      showNotice((first && first.description) || "Could not load students.");
    } else {
      showNotice("");
    }

    setBusy(false);
  }

  subjectFilterButton.addEventListener("click", (event) => {
    event.stopPropagation();
    const willOpen = subjectMenu.hidden;
    subjectMenu.hidden = !willOpen;
    subjectFilterButton.setAttribute("aria-expanded", String(willOpen));
    if (willOpen) {
      renderSubjectMenu();
    }
  });

  document.addEventListener("click", (event) => {
    if (!subjectFilter.contains(event.target)) {
      closeSubjectMenu();
    }
  });

  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      closeSubjectMenu();
    }
  });

  studentSearch.addEventListener("input", () => {
    currentPage = 1;
    renderAll();
  });

  acceptAllButton.addEventListener("click", () => {
    showNotice("Accept all is not connected yet.", false);
  });

  loadData();
})();
