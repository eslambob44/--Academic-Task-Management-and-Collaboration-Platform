// Doctor My Subjects page. All backend requests go through doctorApi.

(function () {
  "use strict";

  const PAGE_SIZE = 5;
  const PICKER_SEARCH_DELAY_MS = 250;

  const resultsHost = document.getElementById("mySubjectsResults");
  const searchInput = document.getElementById("mySubjectsSearch");
  const notice = document.getElementById("mySubjectsNotice");
  const footer = document.getElementById("mySubjectsFooter");
  const rangeLabel = document.getElementById("mySubjectsRange");
  const pagination = document.getElementById("mySubjectsPagination");
  const modalRoot = document.getElementById("teamModalRoot");

  let subjects = [];
  let filteredSubjects = [];
  let currentPage = 1;
  let activeSubject = null;
  let originalTeam = null;
  let draftTeam = null;
  let pickerType = null;
  let pickerSearchTimer = null;
  let pickerRequestId = 0;
  let pickerCandidates = [];
  let pickerSelections = new Map();
  let isSaving = false;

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

  function showNotice(message) {
    notice.textContent = message || "";
    notice.hidden = !message;
  }

  function setBusy(busy) {
    resultsHost.setAttribute("aria-busy", String(busy));
  }

  function asArray(value) {
    return Array.isArray(value) ? value : [];
  }

  function subjectInitials(name) {
    return String(name || "")
      .trim()
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part.charAt(0).toUpperCase())
      .join("");
  }

  function departmentsText(subject) {
    return asArray(subject.departmentNames).filter(Boolean).join(", ") || "—";
  }

  function teamNames(members) {
    return asArray(members)
      .map((member) => member.name)
      .filter(Boolean);
  }

  function makeSubjectCell(subject) {
    const cell = make("div", "doctor-my-subjects-subject-cell");
    const initials = make("span", "doctor-my-subjects-initials", subjectInitials(subject.name));
    const text = make("div", "doctor-my-subjects-subject-text");
    text.append(
      make("span", "doctor-my-subjects-subject-name", subject.name || "Subject"),
      make("span", "doctor-my-subjects-department", departmentsText(subject)),
    );
    cell.append(initials, text);
    return cell;
  }

  function makeNamesCell(names) {
    const cell = make("div", "doctor-my-subjects-members");
    if (names.length === 0) {
      cell.append(make("span", "doctor-my-subjects-member-empty", "Not assigned"));
      return cell;
    }
    names.forEach((name) => cell.append(make("span", "doctor-my-subjects-member-name", name)));
    return cell;
  }

  function makeLeadersCell(leaders) {
    const cell = make("div", "doctor-my-subjects-members doctor-my-subjects-leaders");
    if (leaders.length === 0) {
      cell.append(make("span", "doctor-my-subjects-member-empty", "Not assigned"));
      return cell;
    }

    leaders.forEach((leader) => {
      const item = make("div", "doctor-my-subjects-leader");
      item.append(
        make("span", "doctor-my-subjects-member-name", leader.name || "Student"),
        make("span", "doctor-my-subjects-leader-card", leader.studentCardId || ""),
      );
      cell.append(item);
    });
    return cell;
  }

  function makeEditButton(subject) {
    const button = make("button", "doctor-my-subjects-edit-button", "Edit");
    button.type = "button";
    button.setAttribute("aria-label", `Edit teaching team for ${subject.name || "subject"}`);

    const lightIcon = make("img", "doctor-my-subjects-edit-icon doctor-my-subjects-edit-icon--light");
    const darkIcon = make("img", "doctor-my-subjects-edit-icon doctor-my-subjects-edit-icon--dark");
    lightIcon.src = "./Images/doctor/my-subjects-edit-light.svg";
    darkIcon.src = "./Images/doctor/my-subjects-edit-dark.svg";
    lightIcon.alt = "";
    darkIcon.alt = "";
    lightIcon.width = 16;
    lightIcon.height = 16;
    darkIcon.width = 16;
    darkIcon.height = 16;
    button.prepend(lightIcon, darkIcon);
    button.addEventListener("click", () => openEditor(subject));
    return button;
  }

  function makeSubjectRow(subject) {
    const row = make("div", "doctor-my-subjects-row");
    row.setAttribute("role", "row");
    const subjectCell = makeSubjectCell(subject);
    const doctorsCell = makeNamesCell(teamNames(subject.doctors));
    const tasCell = makeNamesCell(teamNames(subject.tas));
    const leadersCell = makeLeadersCell(asArray(subject.leaders));
    const acceptedCell = make(
      "div",
      "doctor-my-subjects-accepted-count",
      typeof subject.acceptedStudentsCount === "number" ? subject.acceptedStudentsCount : 0,
    );
    const editCell = make("div", "doctor-my-subjects-edit-cell");
    editCell.append(makeEditButton(subject));

    [subjectCell, doctorsCell, tasCell, leadersCell, acceptedCell, editCell].forEach((cell) => {
      cell.setAttribute("role", "cell");
      row.append(cell);
    });
    return row;
  }

  function makePageButton(label, kind, disabled, onClick) {
    const button = make("button", `doctor-my-subjects-page-button doctor-my-subjects-page-button--${kind}`);
    button.type = "button";
    button.disabled = disabled;
    button.setAttribute("aria-label", label);

    const lightIcon = make("img", "doctor-my-subjects-page-icon doctor-my-subjects-page-icon--light");
    const darkIcon = make("img", "doctor-my-subjects-page-icon doctor-my-subjects-page-icon--dark");
    lightIcon.src = `./Images/doctor/subjects-chevron-${disabled ? "muted" : "active"}-light.svg`;
    darkIcon.src = `./Images/doctor/subjects-chevron-${disabled ? "muted" : "active"}-dark.svg`;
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
    pagination.replaceChildren();
    pagination.hidden = false;

    pagination.append(
      makePageButton("Previous page", "previous", currentPage === 1, () => {
        currentPage -= 1;
        renderTable();
      }),
    );

    const startPage = Math.max(1, Math.min(currentPage - 1, pageCount - 2));
    const endPage = Math.min(pageCount, startPage + 2);
    for (let page = startPage; page <= endPage; page += 1) {
      const button = make("button", "doctor-my-subjects-page-button", page);
      button.type = "button";
      button.setAttribute("aria-label", `Page ${page}`);
      if (page === currentPage) {
        button.classList.add("is-current");
        button.setAttribute("aria-current", "page");
      }
      button.addEventListener("click", () => {
        currentPage = page;
        renderTable();
      });
      pagination.append(button);
    }

    pagination.append(
      makePageButton("Next page", "next", currentPage === pageCount, () => {
        currentPage += 1;
        renderTable();
      }),
    );
  }

  function renderTable() {
    resultsHost.classList.remove("doctor-my-subjects-results--empty");
    if (filteredSubjects.length === 0) {
      const message = subjects.length === 0 ? "No subjects yet." : "No matching subjects.";
      resultsHost.replaceChildren(make("p", "doctor-my-subjects-empty", message));
      footer.hidden = false;
      rangeLabel.textContent = "Showing 0 of 0";
      pagination.replaceChildren();
      pagination.hidden = true;
      resultsHost.classList.add("doctor-my-subjects-results--empty");
      return;
    }

    const pageCount = Math.ceil(filteredSubjects.length / PAGE_SIZE);
    currentPage = Math.min(Math.max(currentPage, 1), pageCount);
    const startIndex = (currentPage - 1) * PAGE_SIZE;
    const pageRows = filteredSubjects.slice(startIndex, startIndex + PAGE_SIZE);

    const table = make("div", "doctor-my-subjects-table");
    table.setAttribute("role", "table");
    table.setAttribute("aria-label", "My subjects and teaching teams");
    const tableHead = make("div", "doctor-my-subjects-table-head");
    tableHead.setAttribute("role", "row");
    ["Subject", "Doctors", "TA (if assigned)", "Subject leaders", "Accepted students", ""].forEach((label) => {
      const cell = make("div", "doctor-my-subjects-table-heading", label);
      cell.setAttribute("role", "columnheader");
      tableHead.append(cell);
    });
    const body = make("div", "doctor-my-subjects-table-body");
    body.setAttribute("role", "rowgroup");
    pageRows.forEach((subject) => body.append(makeSubjectRow(subject)));
    table.append(tableHead, body);

    const scroll = make("div", "doctor-my-subjects-table-scroll");
    scroll.append(table);
    resultsHost.replaceChildren(scroll);
    footer.hidden = false;
    rangeLabel.textContent = `Showing ${startIndex + 1}–${startIndex + pageRows.length} of ${filteredSubjects.length}`;
    renderPagination(pageCount);
  }

  function filterSubjects() {
    const term = String(searchInput.value || "").trim().toLowerCase();
    filteredSubjects = subjects.filter((subject) =>
      String(subject.name || "").toLowerCase().includes(term),
    );
    currentPage = 1;
    renderTable();
  }

  async function loadSubjects() {
    setBusy(true);
    try {
      const response = await doctorApi.listEnrolledSubjects();
      subjects = Array.isArray(response) ? response : [];
      showNotice("");
      filterSubjects();
    } catch (error) {
      subjects = [];
      filteredSubjects = [];
      showNotice((error && error.description) || "Could not load your subjects.");
      resultsHost.replaceChildren();
      footer.hidden = true;
    } finally {
      setBusy(false);
    }
  }

  function copyTeam(subject) {
    return {
      doctors: asArray(subject.doctors).map((member) => ({ ...member })),
      tas: asArray(subject.tas).map((member) => ({ ...member })),
      leaders: asArray(subject.leaders).map((member) => ({ ...member })),
    };
  }

  function openEditor(subject) {
    activeSubject = subject;
    originalTeam = copyTeam(subject);
    draftTeam = copyTeam(subject);
    isSaving = false;
    renderEditor();
  }

  function makeMemberChip(member, kind) {
    const isOwner = kind === "doctor" && member.isOwner === true;
    const chip = make(
      "div",
      `team-member-chip${isOwner ? " team-member-chip-owner" : ""}${kind === "leader" ? " team-member-chip-leader" : ""}`,
    );

    if (kind === "leader") {
      const details = make("div", "team-member-chip-details");
      details.append(
        make("span", "team-member-chip-name", member.name || "Student"),
        make("span", "team-member-chip-card", member.studentCardId || ""),
      );
      chip.append(details);
    } else {
      chip.append(make("span", "team-member-chip-name", member.name || "Doctor"));
    }

    if (!isOwner) {
      const remove = make("button", "team-member-remove", "×");
      remove.type = "button";
      remove.setAttribute("aria-label", `Remove ${member.name || "member"}`);
      remove.disabled = isSaving;
      remove.addEventListener("click", () => {
        const collection = kind === "doctor" ? "doctors" : kind === "ta" ? "tas" : "leaders";
        if (kind === "leader") {
          draftTeam[collection] = draftTeam[collection].filter(
            (item) => item.studentCardId !== member.studentCardId,
          );
        } else {
          draftTeam[collection] = draftTeam[collection].filter(
            (item) => String(item.doctorId) !== String(member.doctorId),
          );
        }
        renderEditor();
      });
      chip.append(remove);
    }
    return chip;
  }

  function makeTeamSection(title, kind, members, emptyText, countText) {
    const section = make("section", `team-modal-section team-modal-section--${kind}`);
    const header = make("div", "team-modal-section-heading");
    const titleWrap = make("div", "team-modal-section-heading-label");
    titleWrap.append(make("h3", "team-modal-section-title", title));
    if (countText !== undefined) {
      titleWrap.append(make("span", "team-modal-section-count", countText));
    }

    const addLabels = { doctor: "+ Add Doctor", ta: "+ Add TA", leader: "+ Add Leader" };
    const addButton = make("button", "team-modal-add-button", addLabels[kind]);
    addButton.type = "button";
    addButton.disabled = isSaving;
    addButton.addEventListener("click", () => openPicker(kind));
    header.append(titleWrap, addButton);

    const field = make("div", `team-modal-field team-modal-${kind}s-field`);
    if (members.length === 0) {
      field.append(make("p", "team-modal-empty", emptyText));
    } else {
      members.forEach((member) => field.append(makeMemberChip(member, kind)));
    }

    section.append(header, field);
    if (kind === "leader") {
      section.append(
        make(
          "p",
          "team-modal-helper",
          "Choose from existing students. A leader is accepted into the subject automatically.",
        ),
      );
    }
    return section;
  }

  function renderEditor() {
    const overlay = make("div", "doctor-my-subjects-overlay");
    overlay.addEventListener("click", (event) => {
      if (event.target === overlay && !isSaving) {
        closeModal();
      }
    });

    const dialog = make("section", "team-modal");
    dialog.setAttribute("role", "dialog");
    dialog.setAttribute("aria-modal", "true");
    dialog.setAttribute("aria-labelledby", "teamModalTitle");

    const header = make("header", "team-modal-header");
    header.append(make("h2", "team-modal-title", "Edit teaching team"));
    header.firstChild.id = "teamModalTitle";
    const close = make("button", "team-modal-close", "×");
    close.type = "button";
    close.setAttribute("aria-label", "Close edit team dialog");
    close.disabled = isSaving;
    close.addEventListener("click", closeModal);
    header.append(close);

    const subtitle = make(
      "p",
      "team-modal-subject",
      `${activeSubject.name || "Subject"} · ${departmentsText(activeSubject)}`,
    );
    const divider = make("div", "team-modal-divider");
    const sections = make("div", "team-modal-sections");
    sections.append(
      makeTeamSection("Doctors", "doctor", draftTeam.doctors, "No doctor assigned"),
      makeTeamSection("Teaching assistants", "ta", draftTeam.tas, "No teaching assistant assigned"),
      makeTeamSection(
        "Subject leaders",
        "leader",
        draftTeam.leaders,
        "Not assigned",
        `${draftTeam.leaders.length} ${draftTeam.leaders.length === 1 ? "leader" : "leaders"}`,
      ),
    );

    const footer = make("footer", "team-modal-footer");
    footer.append(make("div", "team-modal-footer-divider"));
    const actions = make("div", "team-modal-actions");
    const cancel = make("button", "team-modal-button", "Cancel");
    cancel.type = "button";
    cancel.disabled = isSaving;
    cancel.addEventListener("click", closeModal);
    const save = make("button", "team-modal-button team-modal-button--primary", isSaving ? "Saving…" : "Save changes");
    save.type = "button";
    save.disabled = isSaving;
    save.addEventListener("click", saveTeam);
    actions.append(cancel, save);
    footer.append(actions);

    dialog.append(header, subtitle, divider, sections, footer);
    overlay.append(dialog);
    modalRoot.replaceChildren(overlay);
    modalRoot.hidden = false;
    close.focus();
  }

  function sameMember(left, right, type) {
    if (type === "leader") {
      return left.studentCardId === right.studentCardId;
    }
    return String(left.doctorId) === String(right.doctorId);
  }

  function openPicker(type) {
    pickerType = type;
    pickerCandidates = [];
    pickerSelections = new Map();
    pickerRequestId += 1;
    renderPicker();
  }

  function renderPicker() {
    if (!pickerType || !activeSubject) {
      return;
    }
    const labels = {
      doctor: {
        title: "Add Doctor",
        button: "Add Doctor",
        section: "Existing doctor accounts",
        placeholder: "Search by name",
      },
      ta: {
        title: "Add TA",
        button: "Add TA",
        section: "Existing teaching assistant accounts",
        placeholder: "Search by name",
      },
      leader: {
        title: "Add Leader",
        button: "Add Leader",
        section: "Existing student accounts",
        placeholder: "Search by name or Student ID",
      },
    };
    const copy = labels[pickerType];

    const overlay = make("div", "doctor-my-subjects-overlay");
    const dialog = make("section", "team-picker");
    dialog.setAttribute("role", "dialog");
    dialog.setAttribute("aria-modal", "true");
    dialog.setAttribute("aria-labelledby", "teamPickerTitle");
    const header = make("header", "team-picker-header");
    const title = make("h2", "team-picker-title", copy.title);
    title.id = "teamPickerTitle";
    const close = make("button", "team-picker-close", "×");
    close.type = "button";
    close.setAttribute("aria-label", "Close picker");
    close.addEventListener("click", () => renderEditor());
    header.append(title, close);

    const subtitle = make(
      "p",
      "team-picker-subject",
      `${activeSubject.name || "Subject"} · ${departmentsText(activeSubject)}`,
    );
    const divider = make("div", "team-picker-divider");
    const searchLabel = make("label", "team-picker-search");
    const searchLight = make("img", "doctor-my-subjects-search-icon doctor-my-subjects-search-icon--light");
    const searchDark = make("img", "doctor-my-subjects-search-icon doctor-my-subjects-search-icon--dark");
    searchLight.src = "./Images/doctor/subjects-search-light.svg";
    searchDark.src = "./Images/doctor/subjects-search-dark.svg";
    searchLight.alt = "";
    searchDark.alt = "";
    const search = document.createElement("input");
    search.type = "search";
    search.placeholder = copy.placeholder;
    search.setAttribute("aria-label", search.placeholder);
    searchLabel.append(searchLight, searchDark, search);

    const resultsLabel = make("p", "team-picker-results-label", copy.section);
    const errors = make("div", "team-picker-errors");
    const results = make("div", "team-picker-results");
    const footer = make("footer", "team-picker-footer");
    const selectedCount = make("p", "team-picker-selected-count", "0 selected");
    const actions = make("div", "team-picker-actions");
    const cancel = make("button", "team-picker-button", "Cancel");
    cancel.type = "button";
    cancel.addEventListener("click", () => renderEditor());
    const add = make("button", "team-picker-button team-picker-button--primary", copy.button);
    add.type = "button";
    add.disabled = true;
    actions.append(cancel, add);
    footer.append(selectedCount, actions);

    function updateCount() {
      selectedCount.textContent = `${pickerSelections.size} selected`;
      add.disabled = pickerSelections.size === 0;
    }

    function candidateIsDraftMember(candidate) {
      if (pickerType === "leader") {
        return draftTeam.leaders.some((leader) => leader.studentCardId === candidate.studentCardId);
      }
      return [...draftTeam.doctors, ...draftTeam.tas].some(
        (member) => String(member.doctorId) === String(candidate.doctorId),
      );
    }

    function renderCandidates(candidates) {
      pickerCandidates = candidates.filter((candidate) => !candidateIsDraftMember(candidate));
      results.replaceChildren();
      if (pickerCandidates.length === 0) {
        results.append(make("p", "team-picker-empty", "No matching accounts."));
        updateCount();
        return;
      }
      pickerCandidates.forEach((candidate) => {
        const key = pickerType === "leader" ? candidate.studentCardId : String(candidate.doctorId);
        const chosen = pickerSelections.has(key);
        const row = make("button", `team-picker-result${chosen ? " is-selected" : ""}`);
        row.type = "button";
        row.setAttribute("aria-pressed", String(chosen));
        const checkbox = make("span", `team-picker-checkbox${chosen ? " is-checked" : ""}`);
        checkbox.setAttribute("aria-hidden", "true");
        const text = make("span", "team-picker-result-text");
        text.append(make("span", "team-picker-result-name", candidate.name || "Account"));
        text.append(make("span", "team-picker-result-meta", pickerType === "leader"
          ? candidate.studentCardId
          : candidate.email));
        row.append(checkbox, text);
        row.addEventListener("click", () => {
          if (pickerSelections.has(key)) {
            pickerSelections.delete(key);
          } else {
            pickerSelections.set(key, candidate);
          }
          renderCandidates(pickerCandidates);
        });
        results.append(row);
      });
      updateCount();
    }

    add.addEventListener("click", () => {
      const selected = Array.from(pickerSelections.values());
      if (pickerType === "leader") {
        selected.forEach((candidate) => draftTeam.leaders.push({
          name: candidate.name,
          studentCardId: candidate.studentCardId,
        }));
      } else {
        const target = pickerType === "ta" ? draftTeam.tas : draftTeam.doctors;
        selected.forEach((candidate) => target.push({
          doctorId: candidate.doctorId,
          name: candidate.name,
          email: candidate.email,
          isOwner: false,
        }));
      }
      renderEditor();
    });

    search.addEventListener("input", () => {
      window.clearTimeout(pickerSearchTimer);
      const query = search.value.trim();
      errors.replaceChildren();

      if (!query) {
        pickerCandidates = [];
        pickerSelections.clear();
        results.replaceChildren(make("p", "team-picker-empty", "Search existing accounts."));
        updateCount();
        return;
      }

      const requestId = ++pickerRequestId;
      pickerSearchTimer = window.setTimeout(async () => {
        if (!activeSubject) {
          return;
        }
        try {
          const response = pickerType === "leader"
            ? await doctorApi.searchLeaderCandidates(activeSubject.subjectId, query)
            : await doctorApi.searchDoctorCandidates(activeSubject.subjectId, query);
          if (requestId !== pickerRequestId) {
            return;
          }
          renderCandidates(Array.isArray(response) ? response : []);
        } catch (error) {
          if (requestId !== pickerRequestId) {
            return;
          }
          results.replaceChildren();
          errors.append(
            make("p", "team-picker-error", error.description || "Could not search accounts."),
          );
          pickerCandidates = [];
          pickerSelections.clear();
          updateCount();
        }
      }, PICKER_SEARCH_DELAY_MS);
    });

    overlay.addEventListener("click", (event) => {
      if (event.target === overlay) {
        renderEditor();
      }
    });
    dialog.append(header, subtitle, divider, searchLabel, resultsLabel, errors, results, footer);
    overlay.append(dialog);
    modalRoot.replaceChildren(overlay);
    modalRoot.hidden = false;
    search.focus();

    results.append(make("p", "team-picker-empty", "Search existing accounts."));
  }

  function operationForRemoval(member, collection) {
    if (collection === "leaders") {
      return {
        label: `Remove leader ${member.name}`,
        run: () => doctorApi.removeLeader(activeSubject.subjectId, member.studentCardId),
      };
    }
    return {
      label: `Remove ${collection === "tas" ? "TA" : "Doctor"} ${member.name}`,
      run: () => doctorApi.removeDoctorMember(activeSubject.subjectId, member.doctorId),
    };
  }

  function buildSaveOperations() {
    const operations = [];
    const oldDoctors = originalTeam.doctors.filter((member) => !member.isOwner);
    const newDoctors = draftTeam.doctors.filter((member) => !member.isOwner);

    oldDoctors.forEach((member) => {
      if (!newDoctors.some((item) => sameMember(item, member, "doctor"))) {
        operations.push(operationForRemoval(member, "doctors"));
      }
    });
    originalTeam.tas.forEach((member) => {
      if (!draftTeam.tas.some((item) => sameMember(item, member, "doctor"))) {
        operations.push(operationForRemoval(member, "tas"));
      }
    });
    originalTeam.leaders.forEach((member) => {
      if (!draftTeam.leaders.some((item) => sameMember(item, member, "leader"))) {
        operations.push(operationForRemoval(member, "leaders"));
      }
    });

    newDoctors.forEach((member) => {
      if (!oldDoctors.some((item) => sameMember(item, member, "doctor"))) {
        operations.push({
          label: `Add Doctor ${member.name}`,
          run: () => doctorApi.addDoctor(activeSubject.subjectId, {
            doctorId: member.doctorId,
            role: "Doctor",
          }),
        });
      }
    });
    draftTeam.tas.forEach((member) => {
      if (!originalTeam.tas.some((item) => sameMember(item, member, "doctor"))) {
        operations.push({
          label: `Add TA ${member.name}`,
          run: () => doctorApi.addDoctor(activeSubject.subjectId, {
            doctorId: member.doctorId,
            role: "TA",
          }),
        });
      }
    });
    draftTeam.leaders.forEach((member) => {
      if (!originalTeam.leaders.some((item) => sameMember(item, member, "leader"))) {
        operations.push({
          label: `Add leader ${member.name}`,
          run: () => doctorApi.addLeader(activeSubject.subjectId, member.studentCardId),
        });
      }
    });
    return operations;
  }

  async function saveTeam() {
    const operations = buildSaveOperations();
    if (operations.length === 0) {
      closeModal();
      return;
    }

    isSaving = true;
    renderEditor();
    const failures = [];
    for (const operation of operations) {
      try {
        await operation.run();
      } catch (error) {
        failures.push(`${operation.label}: ${(error && error.description) || "The change failed."}`);
      }
    }

    try {
      const response = await doctorApi.listEnrolledSubjects();
      subjects = Array.isArray(response) ? response : [];
      filterSubjects();
    } catch (error) {
      failures.push(`Refresh subjects: ${(error && error.description) || "Could not refresh the list."}`);
    }

    isSaving = false;
    closeModal();
    if (failures.length > 0) {
      showNotice(`Some team changes did not complete:\n${failures.join("\n")}`);
      return;
    }
    showSuccess();
  }

  function showSuccess() {
    const overlay = make("div", "doctor-my-subjects-overlay");
    const card = make("section", "team-success");
    card.append(
      make("div", "team-success-mark", "✓"),
      make("h2", "team-success-title", "Teaching team updated"),
      make("p", "team-success-description", "Doctors and teaching assistants have been saved."),
      make("p", "team-success-returning", "Returning to My Subjects…"),
    );
    overlay.append(card);
    modalRoot.replaceChildren(overlay);
    modalRoot.hidden = false;
    window.setTimeout(() => {
      modalRoot.replaceChildren();
      modalRoot.hidden = true;
    }, 600);
  }

  function closeModal() {
    if (isSaving) {
      return;
    }
    window.clearTimeout(pickerSearchTimer);
    pickerRequestId += 1;
    modalRoot.replaceChildren();
    modalRoot.hidden = true;
    activeSubject = null;
    originalTeam = null;
    draftTeam = null;
    pickerType = null;
  }

  searchInput.addEventListener("input", filterSubjects);
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !modalRoot.hidden) {
      closeModal();
    }
  });

  loadSubjects();
})();
