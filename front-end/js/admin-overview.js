// Admin Overview page: doctor and subject counts, pending activations and a
// subject preview. All backend calls go through adminApi; this script never
// calls fetch.

(function () {
  "use strict";

  const MAX_PENDING = 3;
  const MAX_SUBJECTS = 5;
  const AVATAR_TONES = ["red", "green", "pink"];
  const SUBJECT_TONES = [
    { pattern: /signal|communication|digital|telecom/i, tone: "purple" },
    { pattern: /thermo|heat|fluid|mechanic/i, tone: "orange" },
    { pattern: /struct|civil|survey/i, tone: "red" },
    { pattern: /build|architect|design/i, tone: "cyan" },
  ];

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
    host.replaceChildren(make("p", "admin-empty", message));
  }

  function updateCounts(doctors) {
    const pending = doctors.filter((doctor) => !doctor.emailConfirmed);

    setText("statTotalDoctors", String(doctors.length));
    setText("statActiveDoctors", String(doctors.length - pending.length));
    setText("statPendingDoctors", String(pending.length));

    return pending;
  }

  function makePendingRow(doctor, index) {
    const name = doctor.name || "Doctor";
    const department = doctor.departmentName || "—";
    const tone = AVATAR_TONES[index % AVATAR_TONES.length];

    const row = make("div", "overview-pending-row");
    const avatar = make(
      "span",
      `admin-avatar admin-avatar--${tone}`,
      initialsOf(name),
    );

    const text = make("span", "overview-row-text");
    text.append(
      make("span", "overview-row-name", name),
      make("span", "overview-row-meta", department),
    );

    const status = make("span", "overview-resend-status");

    const button = make("button", "overview-resend-btn");
    button.type = "button";
    button.append(
      ...makeIcon(
        "./Images/admin/resend-light.svg",
        "./Images/admin/resend-dark.svg",
      ),
      make("span", "", "Resend link"),
    );

    button.addEventListener("click", async () => {
      button.disabled = true;
      status.className = "overview-resend-status";
      status.textContent = "Sending…";

      try {
        await adminApi.resendDoctorConfirmation(doctor.id);
        status.className = "overview-resend-status overview-resend-status--ok";
        status.textContent = "Link sent";
      } catch (error) {
        status.className = "overview-resend-status overview-resend-status--error";
        status.textContent =
          (error && error.description) || "Could not resend the link.";
      } finally {
        button.disabled = false;
      }
    });

    row.append(avatar, text, status, button);
    return row;
  }

  function renderPending(pending) {
    const host = document.getElementById("pendingDoctors");

    if (!host) {
      return;
    }

    if (!pending.length) {
      showEmpty(host, "No pending activations.");
      return;
    }

    host.replaceChildren(...pending.slice(0, MAX_PENDING).map(makePendingRow));
  }

  async function loadDoctors() {
    const host = document.getElementById("pendingDoctors");

    try {
      const response = await adminApi.listDoctors();
      const doctors = Array.isArray(response) ? response : [];
      const pending = updateCounts(doctors);
      renderPending(pending);
    } catch (error) {
      setText("statTotalDoctors", "—");
      setText("statActiveDoctors", "—");
      setText("statPendingDoctors", "—");

      if (host) {
        showEmpty(
          host,
          (error && error.description) || "Could not load doctors.",
        );
      }
    }
  }

  function toneFor(subject) {
    const name = String(subject.name || "");
    const match = SUBJECT_TONES.find((item) => item.pattern.test(name));
    return match ? match.tone : "blue";
  }

  function departmentOf(subject) {
    const names = Array.isArray(subject.departmentNames)
      ? subject.departmentNames.filter(Boolean)
      : [];

    if (names.length) {
      return names.join(", ");
    }

    return subject.departmentName || subject.department || "—";
  }

  function makeSubjectRow(subject) {
    const name = subject.name || "Subject";
    const tone = toneFor(subject);

    const row = make("div", "overview-subject-row");
    const tile = make(
      "span",
      `subject-tile subject-tile--${tone} overview-subject-tile`,
      initialsOf(name),
    );

    const text = make("span", "overview-row-text");
    text.append(
      make("span", "overview-row-name", name),
      make("span", "overview-row-meta", departmentOf(subject)),
    );

    row.append(tile, text);
    return row;
  }

  function renderSubjects(subjects) {
    const host = document.getElementById("subjectsList");

    if (!host) {
      return;
    }

    if (!subjects.length) {
      showEmpty(host, "No subjects yet.");
      return;
    }

    host.replaceChildren(
      ...subjects.slice(0, MAX_SUBJECTS).map(makeSubjectRow),
    );
  }

  async function loadSubjects() {
    const host = document.getElementById("subjectsList");

    try {
      const response = await adminApi.listSubjects();
      const subjects = Array.isArray(response) ? response : [];

      setText("statSubjects", String(subjects.length));
      renderSubjects(subjects);
    } catch (error) {
      setText("statSubjects", "—");

      if (host) {
        showEmpty(
          host,
          (error && error.description) || "Could not load subjects.",
        );
      }
    }
  }

  loadDoctors();
  loadSubjects();
})();
