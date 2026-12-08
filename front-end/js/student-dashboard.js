// Student Dashboard page.
// Loads enrolled subjects + assignments, computes KPIs, renders all cards.
// All backend calls go through studentApi; this script never calls fetch.
// Body role: student. Protected by js/role-guard.js.

(function () {
  "use strict";

  const PAGE_SIZE = 5;

  // Elements
  const statActiveSubjects = document.getElementById("statActiveSubjects");
  const statActiveSubjectsSub = document.getElementById(
    "statActiveSubjectsSub",
  );
  const statAverageGrade = document.getElementById("statAverageGrade");
  const statAverageGradeSub = document.getElementById("statAverageGradeSub");
  const statAssignmentsSubmitted = document.getElementById(
    "statAssignmentsSubmitted",
  );
  const statAssignmentsSubmittedSub = document.getElementById(
    "statAssignmentsSubmittedSub",
  );

  const upcomingLoading = document.getElementById("upcomingLoading");
  const upcomingEmpty = document.getElementById("upcomingEmpty");
  const upcomingContainer = document.querySelector(
    ".student-dashboard-upcoming",
  );

  const subjectsLoading = document.getElementById("subjectsLoading");
  const subjectsEmpty = document.getElementById("subjectsEmpty");
  const subjectsContainer = document.querySelector(
    ".student-dashboard-subjects",
  );

  const gradesBody = document.getElementById("gradesBody");
  const gradesEmpty = document.getElementById("gradesEmpty");
  const gradesPagination = document.getElementById("gradesPagination");
  const gradesPrev = document.getElementById("gradesPrev");
  const gradesNext = document.getElementById("gradesNext");
  const gradesPageNumbers = document.getElementById("gradesPageNumbers");
  const gradesRange = document.getElementById("gradesRange");

  // State
  let allSubjects = [];
  let allGradedAssignments = [];
  let allTodoAssignments = [];
  let gradesCurrentPage = 1;
  let requestSequence = 0;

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

  function initialsOf(name) {
    return String(name || "")
      .trim()
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part.charAt(0).toUpperCase())
      .join("");
  }

  function formatDate(dateString) {
    if (!dateString) return "—";
    try {
      const date = new Date(dateString);
      return date.toLocaleDateString("en-GB", {
        day: "2-digit",
        month: "short",
        year: "numeric",
      });
    } catch {
      return "—";
    }
  }

  function daysLeft(deadlineUtc) {
    if (!deadlineUtc) return null;
    try {
      const deadline = new Date(deadlineUtc);
      const now = new Date();
      const diffMs = deadline - now;
      const diffDays = Math.ceil(diffMs / (1000 * 60 * 60 * 24));
      return diffDays;
    } catch {
      return null;
    }
  }

  function daysLeftLabel(days) {
    if (days === null) return "—";
    if (days < 0) return "Overdue";
    if (days === 0) return "Due today";
    return `${days} day${days === 1 ? "" : "s"} left`;
  }

  function setText(id, value) {
    const el = document.getElementById(id);
    if (el) el.textContent = value;
  }

  // Render KPI cards
  function renderStats() {
    const activeCount = allSubjects.filter((s) => s.status === "joined").length;
    setText("statActiveSubjects", String(activeCount));
    setText("statActiveSubjectsSub", "Spring 2027"); // static for now

    const gradedCount = allGradedAssignments.length;
    const avgGrade =
      gradedCount > 0
        ? (
            allGradedAssignments.reduce(
              (sum, a) =>
                sum +
                (typeof a.grade === "number" && typeof a.maxGrade === "number"
                  ? (a.grade / a.maxGrade) * 100
                  : 0),
              0,
            ) / gradedCount
          ).toFixed(1)
        : "0";
    setText("statAverageGrade", `${avgGrade}%`);
    setText(
      "statAverageGradeSub",
      `Across ${gradedCount} graded assignment${gradedCount !== 1 ? "s" : ""}`,
    );

    const totalAssignments =
      allTodoAssignments.length + allGradedAssignments.length;
    setText("statAssignmentsSubmitted", String(gradedCount));
    setText("statAssignmentsSubmittedSub", `of ${totalAssignments} this term`);
  }

  // Render Upcoming Assignments
  function renderUpcoming() {
    upcomingLoading.hidden = true;
    upcomingContainer.removeChild(upcomingLoading);

    if (!allTodoAssignments.length) {
      upcomingEmpty.hidden = false;
      return;
    }

    upcomingEmpty.hidden = true;

    const rows = make("div", "student-dashboard-upcoming-rows");
    rows.setAttribute("role", "list");

    allTodoAssignments.slice(0, 5).forEach((assignment) => {
      // Find the enrolled subject to get doctor names
      const enrolledSubject = allSubjects.find(
        (s) => s.enrolledSubjectId === assignment.enrolledSubjectId,
      );
      const doctorNames = Array.isArray(enrolledSubject?.doctorNames)
        ? enrolledSubject.doctorNames
        : [];
      const doctorCount = doctorNames.length > 0 ? doctorNames.length : 1;

      const row = make("div", "student-dashboard-upcoming-row");
      row.setAttribute("role", "listitem");

      const codeBadge = make(
        "div",
        "student-dashboard-code-badge",
        initialsOf(assignment.subjectName || "SJ"),
      );

      const info = make("div", "student-dashboard-upcoming-info");
      const name = make(
        "p",
        "student-dashboard-upcoming-name",
        assignment.assignmentName || "Assignment",
      );
      const meta = make(
        "p",
        "student-dashboard-upcoming-meta",
        `${assignment.subjectName || "Subject"} · Dr. ${doctorNames[0] || "Unknown"} +${doctorCount}`,
      );
      info.append(name, meta);

      const date = make(
        "p",
        "student-dashboard-upcoming-date",
        formatDate(assignment.deadlineUtc),
      );
      date.style.margin = 0;
      date.style.fontSize = "12px";
      date.style.lineHeight = "18px";
      date.style.color = "var(--text-secondary)";
      date.style.whiteSpace = "nowrap";

      const days = daysLeft(assignment.deadlineUtc);
      const pill = make(
        "span",
        "student-dashboard-days-pill",
        daysLeftLabel(days),
      );
      pill.setAttribute("aria-label", daysLeftLabel(days));

      const openBtn = make("button", "student-dashboard-open-btn", "Open");
      openBtn.type = "button";
      openBtn.addEventListener("click", () => {
        window.location.href = `student-assignments.html?assignment=${assignment.assignmentId}`;
      });

      row.append(codeBadge, info, date, pill, openBtn);
      rows.append(row);
    });

    upcomingContainer.append(rows);
  }

  // Render My Subjects
  function renderSubjects() {
    subjectsLoading.hidden = true;
    subjectsContainer.removeChild(subjectsLoading);

    const joinedSubjects = allSubjects.filter((s) => s.status === "joined");

    if (!joinedSubjects.length) {
      subjectsEmpty.hidden = false;
      return;
    }

    subjectsEmpty.hidden = true;

    const tiles = make("div", "student-dashboard-subject-tiles");
    tiles.setAttribute("role", "list");

    joinedSubjects.forEach((subject) => {
      const tile = make("div", "student-dashboard-subject-tile");
      tile.setAttribute("role", "listitem");

      const codeBadge = make(
        "div",
        "student-dashboard-code-badge",
        initialsOf(subject.subjectName || "SJ"),
      );

      const info = make("div", "student-dashboard-subject-info");
      const name = make(
        "p",
        "student-dashboard-subject-name",
        subject.subjectName || "Subject",
      );
      const doctorNames = Array.isArray(subject.doctorNames)
        ? subject.doctorNames
        : [];
      const meta = make(
        "p",
        "student-dashboard-subject-meta",
        `Dr. ${doctorNames[0] || "Unknown"} ${doctorNames.length > 1 ? "+" + doctorNames.length : ""}`,
      );
      info.append(name, meta);

      const chevron = make("img", "student-dashboard-chevron");
      chevron.src = "./Images/student/subjects-chevron-light.svg";
      chevron.alt = "";
      chevron.width = 20;
      chevron.height = 20;
      // dark version
      const chevronDark = make(
        "img",
        "student-dashboard-chevron student-dashboard-chevron--dark",
      );
      chevronDark.src = "./Images/student/subjects-chevron-dark.svg";
      chevronDark.alt = "";
      chevronDark.width = 20;
      chevronDark.height = 20;

      tile.append(codeBadge, info, chevron, chevronDark);
      tile.addEventListener("click", () => {
        window.location.href = `student-assignments.html?subject=${subject.enrolledSubjectId}`;
      });
      tiles.append(tile);
    });

    subjectsContainer.append(tiles);
  }

  // Render Latest Grades with pagination
  function renderGrades() {
    if (!allGradedAssignments.length) {
      gradesBody.innerHTML = "";
      gradesEmpty.hidden = false;
      gradesPagination.hidden = true;
      return;
    }

    gradesEmpty.hidden = true;

    const pageCount = Math.ceil(allGradedAssignments.length / PAGE_SIZE);
    gradesCurrentPage = Math.min(Math.max(gradesCurrentPage, 1), pageCount);
    const startIndex = (gradesCurrentPage - 1) * PAGE_SIZE;
    const pageAssignments = allGradedAssignments.slice(
      startIndex,
      startIndex + PAGE_SIZE,
    );

    gradesBody.innerHTML = "";

    pageAssignments.forEach((assignment) => {
      const row = make("div", "student-dashboard-grade-row");
      row.setAttribute("role", "row");

      const subjectCell = make("div", "student-dashboard-grade-subject");
      subjectCell.setAttribute("role", "cell");
      const badge = make(
        "span",
        "student-dashboard-grade-badge",
        initialsOf(assignment.subjectName || "SJ"),
      );
      const name = make(
        "span",
        "student-dashboard-grade-subject-name",
        assignment.subjectName || "Subject",
      );
      subjectCell.append(badge, name);

      const assignmentCell = make("div", "student-dashboard-grade-assignment");
      assignmentCell.setAttribute("role", "cell");
      assignmentCell.textContent = assignment.assignmentName || "Assignment";

      const gradeCell = make("div", "student-dashboard-grade-value");
      gradeCell.setAttribute("role", "cell");
      gradeCell.style.textAlign = "right";
      if (assignment.grade < assignment.maxGrade / 2)
        gradeCell.style.color = "red";
      gradeCell.textContent =
        typeof assignment.grade === "number"
          ? `${assignment.grade.toFixed(1)} / ${assignment.maxGrade}`
          : "—";

      const gradedDateCell = make("div", "student-dashboard-grade-date");
      gradedDateCell.setAttribute("role", "cell");
      gradedDateCell.style.textAlign = "right";
      gradedDateCell.textContent = formatDate(assignment.deadlineUtc);

      row.append(subjectCell, assignmentCell, gradeCell, gradedDateCell);
      gradesBody.append(row);
    });

    // Pagination
    gradesPagination.hidden = pageCount <= 1;
    if (pageCount <= 1) return;

    gradesRange.textContent =
      "Showing " + startIndex + "\u2013" + (startIndex + pageAssignments.length) + " of " + allGradedAssignments.length;

    gradesPrev.disabled = gradesCurrentPage === 1;
    gradesNext.disabled = gradesCurrentPage === pageCount;

    gradesPageNumbers.innerHTML = "";
    for (let page = 1; page <= pageCount; page++) {
      const btn = make(
        "button",
        "student-dashboard-page-btn student-dashboard-page-btn--number",
        page,
      );
      btn.type = "button";
      btn.setAttribute("aria-label", `Page ${page}`);
      if (page === gradesCurrentPage) {
        btn.classList.add("is-current");
        btn.setAttribute("aria-current", "page");
      }
      btn.addEventListener("click", () => {
        gradesCurrentPage = page;
        renderGrades();
      });
      gradesPageNumbers.append(btn);
    }
  }

  // Show notice (error)
  function showNotice(message) {
    // Could add a toast or use existing notice element
    console.warn("[Dashboard] " + message);
  }

  // Load all data
  async function load() {
    const sequence = ++requestSequence;

    upcomingLoading.hidden = false;
    subjectsLoading.hidden = false;
    gradesBody.innerHTML =
      '<p class="student-dashboard-loading">Loading grades…</p>';

    try {
      const [subjectsResult, gradedResult, todoResult] =
        await Promise.allSettled([
          studentApi.listEnrolledSubjects(),
          studentApi.listAssignments({ status: "Graded" }),
          studentApi.listAssignments({ status: "ToDo" }),
        ]);

      if (sequence !== requestSequence) return;

      allSubjects =
        subjectsResult.status === "fulfilled" &&
        Array.isArray(subjectsResult.value)
          ? subjectsResult.value
          : [];

      allGradedAssignments =
        gradedResult.status === "fulfilled" && Array.isArray(gradedResult.value)
          ? gradedResult.value
          : [];

      allTodoAssignments =
        todoResult.status === "fulfilled" && Array.isArray(todoResult.value)
          ? todoResult.value
          : [];

      renderStats();
      renderUpcoming();
      renderSubjects();
      renderGrades();
    } catch (error) {
      if (sequence !== requestSequence) return;
      showNotice(
        (error && error.description) || "Could not load dashboard data.",
      );
      upcomingLoading.hidden = true;
      subjectsLoading.hidden = true;
      upcomingEmpty.hidden = false;
      subjectsEmpty.hidden = false;
      gradesBody.innerHTML = "";
      gradesEmpty.hidden = false;
      gradesPagination.hidden = true;
    }
  }

  // Pagination events
  gradesPrev.addEventListener("click", () => {
    if (gradesCurrentPage > 1) {
      gradesCurrentPage--;
      renderGrades();
    }
  });

  gradesNext.addEventListener("click", () => {
    const pageCount = Math.ceil(allGradedAssignments.length / PAGE_SIZE);
    if (gradesCurrentPage < pageCount) {
      gradesCurrentPage++;
      renderGrades();
    }
  });

  load();
})();
