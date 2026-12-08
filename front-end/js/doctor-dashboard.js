// Doctor Dashboard page.
// Real data from doctorApi: enrolled subjects, pending requests.
// Never calls fetch directly.

(function () {
  "use strict";

  const AVATAR_TONES = ["blue", "purple", "cyan"];
  const SUBJECT_TILE_INITIALS = {
    "Software Engineering": "SE",
    "Operating Systems": "OS",
    "Computer Networks": "CN",
  };

  const REQUEST_DOT_COUNT = {
    5: "5 requests",
    4: "4 requests",
    3: "3 requests",
  };

  function setText(id, value) {
    const element = document.getElementById(id);
    if (element) {
      element.textContent = value;
    }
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

  function makeIcon(lightSrc, darkSrc) {
    const light = make("img", "theme-icon theme-icon--light");
    light.src = lightSrc;
    light.alt = "";
    light.width = 20;
    light.height = 20;

    const dark = make("img", "theme-icon theme-icon--dark");
    dark.src = darkSrc;
    dark.alt = "";
    dark.width = 20;
    dark.height = 20;

    return [light, dark];
  }

  function showEmpty(host, message) {
    host.replaceChildren(make("p", "dashboard-empty", message));
  }

  function toneFor(index) {
    return AVATAR_TONES[index % AVATAR_TONES.length];
  }

  // --- Stat cards ---

  function renderStats(subjects, pendingRequests) {
    setText("statMySubjects", String(subjects.length));
    setText("statPendingRequests", String(pendingRequests.length));

    const subjectsWithRequests = new Set(
      pendingRequests.map((request) => request.subjectId),
    );
    setText("statSubjectsWithRequests", String(subjectsWithRequests.size));
  }

  // --- Subject cards ---

  function makeSubjectCard(subject) {
    const name = subject.name || "Subject";
    const index = Math.abs(
      name.split("").reduce((acc, ch) => acc + ch.charCodeAt(0), 0),
    );
    const tone = toneFor(index);
    const initials = SUBJECT_TILE_INITIALS[name] || initialsOf(name);
    const department = Array.isArray(subject.departmentNames)
      ? subject.departmentNames.filter(Boolean).join(", ") || "—"
      : "—";

    const card = make("div", "dashboard-subject-card");

    const head = make("div", "dashboard-subject-head");
    const tile = make(
      "div",
      `dashboard-subject-tile dashboard-subject-tile--${tone}`,
      initials,
    );
    const title = make("h3", "dashboard-subject-title", name);
    const departmentP = make("p", "dashboard-subject-department", department);
    const subjectText = make("div", "dashboard-subject-text");
    subjectText.append(title, departmentP);
    const divider = make("div", "dashboard-subject-divider");
    head.append(tile, subjectText, divider);

    const list = make("div", "dashboard-subject-list");

    const doctorsRow = make("div", "dashboard-subject-list-row");
    const doctorsRole = make("span", "dashboard-subject-list-role", "Doctors");
    const doctorsValue = make(
      "span",
      "dashboard-subject-list-value",
      subject.doctors && subject.doctors.length
        ? subject.doctors.map((d) => d.name).join(", ")
        : "Not assigned",
    );
    doctorsRow.append(doctorsRole, doctorsValue);

    const tasRow = make("div", "dashboard-subject-list-row");
    const tasRole = make("span", "dashboard-subject-list-role", "TA");
    const tasValue = make(
      "span",
      "dashboard-subject-list-value",
      subject.tas && subject.tas.length
        ? subject.tas.map((t) => t.name).join(", ")
        : "Not assigned",
    );
    tasRow.append(tasRole, tasValue);

    const leadersRow = make("div", "dashboard-subject-list-row");
    const leadersRole = make("span", "dashboard-subject-list-role", "Leaders");
    const leadersValue = make(
      "span",
      "dashboard-subject-list-value",
      subject.leaders && subject.leaders.length
        ? subject.leaders.map((l) => l.name).join(", ")
        : "Not assigned",
    );
    leadersRow.append(leadersRole, leadersValue);

    list.append(doctorsRow, tasRow, leadersRow);

    const footer = make("div", "dashboard-subject-footer");
    const acceptedLabel = make("span", "", "Accepted students");
    const acceptedCount = make(
      "span",
      "count",
      typeof subject.acceptedStudentsCount === "number"
        ? subject.acceptedStudentsCount
        : 0,
    );

    footer.append(acceptedLabel, acceptedCount);

    card.append(head, list, footer);
    return card;
  }

  function renderSubjects(subjects) {
    const host = document.getElementById("subjectGrid");
    if (!host) {
      return;
    }

    if (!subjects.length) {
      showEmpty(host, "No subjects yet.");
      return;
    }

    host.replaceChildren(...subjects.map(makeSubjectCard));
  }

  // --- Request rows ---

  function makeRequestRow(request) {
    const row = make("div", "dashboard-request-row");

    const tile = make(
      "div",
      "dashboard-request-tile dashboard-request-tile--blue",
      request.subjectName ? initialsOf(request.subjectName) : "SJ",
    );

    const info = make("div", "dashboard-request-info");
    const subjectP = make(
      "p",
      "dashboard-request-subject",
      request.subjectName || "Subject",
    );
    const departmentP = make(
      "p",
      "dashboard-request-department",
      request.departmentName || "—",
    );

    const count =
      REQUEST_DOT_COUNT[request.pendingCount] ||
      `${request.pendingCount || 0} requests`;
    const badge = make("div", "dashboard-request-badge");
    badge.innerHTML = [
      `<div class="dashboard-request-badge-dot"></div>`,
      `<span>${count}</span>`,
    ].join("");

    const reviewBtn = make("button", "dashboard-review-btn", "Review");
    reviewBtn.type = "button";

    info.append(subjectP, departmentP);
    row.append(tile, info, badge, reviewBtn);
    return row;
  }

  function renderRequests(requests) {
    const host = document.getElementById("requestList");
    if (!host) {
      return;
    }

    if (!requests.length) {
      showEmpty(host, "No pending requests.");
      return;
    }

    host.replaceChildren(...requests.map(makeRequestRow));
  }

  // --- Load ---

  async function load() {
    const statGrid = document.querySelector(".dashboard-stat-grid");
    const subjectGrid = document.getElementById("subjectGrid");
    const requestList = document.getElementById("requestList");

    try {
      const [subjectsResponse, requestsResponse] = await Promise.allSettled([
        doctorApi.listEnrolledSubjects(),
        doctorApi.listPendingRequests(),
      ]);

      const subjects =
        subjectsResponse.status === "fulfilled" &&
        Array.isArray(subjectsResponse.value)
          ? subjectsResponse.value
          : [];
      const pendingRequests =
        requestsResponse.status === "fulfilled" &&
        Array.isArray(requestsResponse.value)
          ? requestsResponse.value
          : [];

      renderStats(subjects, pendingRequests);
      renderSubjects(subjects);
      renderRequests(pendingRequests);
    } catch (error) {
      setText("statMySubjects", "—");
      setText("statPendingRequests", "—");
      setText("statSubjectsWithRequests", "—");

      if (subjectGrid) {
        showEmpty(
          subjectGrid,
          (error && error.description) || "Could not load subjects.",
        );
      }
      if (requestList) {
        showEmpty(
          requestList,
          (error && error.description) || "Could not load requests.",
        );
      }
    }
  }

  load();
})();
