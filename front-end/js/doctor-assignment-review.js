(function () {
    "use strict";

    const assignmentIdParam = new URLSearchParams(window.location.search).get("assignment");
    const studentIdParam = new URLSearchParams(window.location.search).get("student");
    const subjectParam = new URLSearchParams(window.location.search).get("subject");

    const breadcrumb = document.getElementById("breadcrumb");
    const bcSubject = document.getElementById("bcSubject");
    const bcAssignment = document.getElementById("bcAssignment");
    const backLink = document.getElementById("backLink");
    const eyebrow = document.getElementById("eyebrow");
    const studentNameEl = document.getElementById("studentName");
    const statusBadge = document.getElementById("statusBadge");
    const metaText = document.getElementById("metaText");
    const prevBtn = document.getElementById("prevBtn");
    const nextBtn = document.getElementById("nextBtn");
    const navCounter = document.getElementById("navCounter");
    const fileList = document.getElementById("fileList");
    const feedbackTextarea = document.getElementById("feedbackTextarea");
    const gradeInput = document.getElementById("gradeInput");
    const gradeSuffix = document.getElementById("gradeSuffix");
    const maxGradeHelper = document.getElementById("maxGradeHelper");
    const gradeError = document.getElementById("gradeError");
    const assignmentSubject = document.getElementById("assignmentSubject");
    const assignmentDue = document.getElementById("assignmentDue");
    const assignmentMaxGrade = document.getElementById("assignmentMaxGrade");
    const assignmentSubmissions = document.getElementById("assignmentSubmissions");
    const cancelBtn = document.getElementById("cancelBtn");
    const saveBtn = document.getElementById("saveBtn");
    const topNotice = document.getElementById("topNotice");

    let assignmentData = null;
    let submissionData = null;
    let allSubmissions = [];
    let submissionsSummary = null;
    let currentStudentIndex = -1;
    let maxGrade = 0;

    function showNotice(message, isInfo) {
        topNotice.textContent = message;
        topNotice.hidden = false;
        if (isInfo) {
            topNotice.classList.add("doctor-assignment-review-notice--info");
        } else {
            topNotice.classList.remove("doctor-assignment-review-notice--info");
        }
    }

    function showBusy(busy) {
        const fileList = document.getElementById("fileList");
        if (fileList) {
            fileList.setAttribute("aria-busy", String(busy));
        }
    }

    function resolvedSubjectId() {
        if (subjectParam) {
            return subjectParam;
        }

        if (assignmentData && assignmentData.enrolledSubjectId) {
            return String(assignmentData.enrolledSubjectId);
        }

        return "";
    }

    function addNoticeLink(href, text) {
        const link = document.createElement("a");
        link.className = "doctor-assignment-review-notice-link";
        link.href = href;
        link.textContent = text;
        topNotice.append(document.createElement("br"), link);
    }

    function parseUtc(isoValue) {
        if (!isoValue) return new Date(NaN);
        const s = String(isoValue).trim();
        return new Date(s.endsWith("Z") ? s : s + "Z");
    }

    function formatDateTime(utcString) {
        if (!utcString) return "";
        const date = parseUtc(utcString);
        return date.toLocaleString("en-US", {
            month: "short",
            day: "numeric",
            year: "numeric",
            hour: "numeric",
            minute: "2-digit",
            hour12: true,
        });
    }

    function formatDate(utcString) {
        if (!utcString) return "";
        const date = parseUtc(utcString);
        return date.toLocaleDateString("en-US", {
            month: "short",
            day: "numeric",
            year: "numeric",
        });
    }

    function formatFileSize(bytes) {
        if (bytes === 0) return "0 B";
        const k = 1024;
        const sizes = ["B", "KB", "MB", "GB"];
        const i = Math.floor(Math.log(bytes) / Math.log(k));
        return parseFloat((bytes / Math.pow(k, i)).toFixed(1)) + " " + sizes[i];
    }

    function getFileExtension(fileName) {
        const parts = fileName.split(".");
        return parts.length > 1 ? parts[parts.length - 1].toUpperCase() : "";
    }

    function getFileMimeCategory(fileName) {
        const ext = getFileExtension(fileName).toLowerCase();
        if (ext === "pdf") return "pdf";
        if (["jpg", "jpeg", "png", "gif", "webp", "svg", "bmp", "ico"].includes(ext)) return "image";
        return "unknown";
    }

    function handleFileAction(file, action) {
        if (!submissionData || !submissionData.submissionId) return;

        if (action === "delete") {
            confirmModal.show({
                title: "Delete file?",
                message: "Are you sure you want to delete \"" + file.fileName + "\"? This action cannot be undone.",
                confirmText: "Delete",
                cancelText: "Cancel",
                variant: "danger"
            }).then(function (confirmed) {
                if (confirmed) {
                    deleteSubmissionFile(file);
                }
            });
            return;
        }

        // action === "view"
        const filename = file.fileName;
        const category = getFileMimeCategory(filename);
        const mimeType = category === "pdf" ? "application/pdf" :
                         category === "image" ? "image/*" : "";

        // For non-viewable types, just download directly
        if (category !== "pdf" && category !== "image") {
            doctorApi
                .downloadSubmissionFile(submissionData.submissionId, file.fileId)
                .then((result) => {
                    const url = URL.createObjectURL(result.blob);
                    const downloadFilename = result.filename || filename;
                    const link = document.createElement("a");
                    link.href = url;
                    link.download = downloadFilename;
                    document.body.append(link);
                    link.click();
                    link.remove();
                    URL.revokeObjectURL(url);
                })
                .catch((error) => {
                    showNotice((error && error.description) || "The file could not be opened.");
                });
            return;
        }

        // For viewable types (PDF/image), show loading modal first
        if (window.fileViewerModal) {
            window.fileViewerModal.show({ filename: filename, mimeType: mimeType, loading: true });
        }

        doctorApi
            .downloadSubmissionFile(submissionData.submissionId, file.fileId)
            .then((result) => {
                const url = URL.createObjectURL(result.blob);
                const downloadFilename = result.filename || filename;

                if (window.fileViewerModal) {
                    window.fileViewerModal.setContent({ url: url, filename: downloadFilename, mimeType: mimeType, blob: result.blob })
                        .finally(function () {
                            URL.revokeObjectURL(url);
                        });
                } else {
                    // Fallback: open in new tab
                    window.open(url, "_blank");
                    setTimeout(() => URL.revokeObjectURL(url), 1000);
                }
            })
            .catch((error) => {
                if (window.fileViewerModal) {
                    window.fileViewerModal.hide();
                }
                showNotice((error && error.description) || "The file could not be opened.");
            });
    }

    function deleteSubmissionFile(file) {
        if (!submissionData || !submissionData.submissionId) return;

        showBusy(true);
        doctorApi
            .removeFileFromSubmission(submissionData.submissionId, file.fileId)
            .then(function () {
                // Remove from UI
                submissionData.files = submissionData.files.filter(function (f) { return f.fileId !== file.fileId; });
                renderFileList(submissionData.files);
                showNotice("File deleted successfully.");
            })
            .catch(function (error) {
                showNotice((error && error.description) || "The file could not be deleted.");
            })
            .finally(function () {
                showBusy(false);
            });
    }

    function renderFileList(files) {
        fileList.replaceChildren();
        if (!files || files.length === 0) {
            const noFile = document.createElement("div");
            noFile.className = "doctor-assignment-review-no-file";
            const title = document.createElement("p");
            title.className = "doctor-assignment-review-no-file-title";
            title.textContent = "No file submitted";
            const text = document.createElement("p");
            text.className = "doctor-assignment-review-no-file-text";
            text.textContent = "The student did not upload anything before the deadline.";
            noFile.append(title, text);
            fileList.append(noFile);
            return;
        }

        files.forEach(function (file) {
            const row = document.createElement("div");
            row.className = "doctor-assignment-review-file-row";

            const chip = document.createElement("span");
            chip.className = "doctor-assignment-review-file-chip";
            chip.textContent = getFileExtension(file.fileName) || "FILE";

            const info = document.createElement("div");
            info.className = "doctor-assignment-review-file-info";

            const nameBtn = document.createElement("button");
            nameBtn.className = "doctor-assignment-review-file-name";
            nameBtn.textContent = file.fileName;
            nameBtn.type = "button";
            nameBtn.addEventListener("click", function () {
                if (submissionData && submissionData.submissionId) {
                    handleFileAction(file, "view");
                }
            });

            const deleteBtn = document.createElement("button");
            deleteBtn.className = "doctor-assignment-review-file-delete";
            deleteBtn.type = "button";
            deleteBtn.setAttribute("aria-label", "Delete " + file.fileName);
            deleteBtn.innerHTML = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><polyline points="3 6 5 6 21 6"></polyline><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"></path></svg>';
            deleteBtn.addEventListener("click", function () {
                if (submissionData && submissionData.submissionId) {
                    handleFileAction(file, "delete");
                }
            });

            const size = document.createElement("span");
            size.className = "doctor-assignment-review-file-size";
            
            const metaParts = [];
            metaParts.push(formatFileSize(file.sizeInBytes));
            if (submissionData && submissionData.submittedAtUtc) {
                metaParts.push("Submitted " + formatDateTime(submissionData.submittedAtUtc));
            }
            size.textContent = metaParts.join(" \u00b7 ");

            info.append(nameBtn, size);
            row.append(chip, info, deleteBtn);
            fileList.append(row);
        });
    }

    function setGradingStateUI(state) {
        statusBadge.classList.remove(
            "doctor-assignment-review-badge--to-grade",
            "doctor-assignment-review-badge--graded",
            "doctor-assignment-review-badge--not-submitted"
        );

        if (state === "ToGrade") {
            statusBadge.classList.add("doctor-assignment-review-badge--to-grade");
            statusBadge.textContent = "To grade";
        } else if (state === "Graded") {
            statusBadge.classList.add("doctor-assignment-review-badge--graded");
            statusBadge.textContent = "Graded";
        } else if (state === "NotSubmitted") {
            statusBadge.classList.add("doctor-assignment-review-badge--not-submitted");
            statusBadge.textContent = "Not submitted";
        }

        const isNotSubmitted = state === "NotSubmitted";
        gradeInput.disabled = isNotSubmitted;
        feedbackTextarea.disabled = isNotSubmitted;
        saveBtn.disabled = isNotSubmitted;

        if (isNotSubmitted) {
            saveBtn.title = "There is no submission to grade.";
            gradeInput.placeholder = "";
            gradeInput.value = "";
            feedbackTextarea.value = "";
            gradeHelper.textContent = "The student did not submit this assignment.";
        } else {
            saveBtn.title = "";
            gradeInput.placeholder = "Enter grade";
            if (submissionData.grade !== null && submissionData.grade !== undefined) {
                gradeInput.value = submissionData.grade.toString();
                gradeHelper.textContent = "Enter a number from 0 to " + maxGrade + " to change it.";
            } else {
                gradeHelper.textContent = "Enter a number from 0 to " + maxGrade + " (assignment max grade).";
            }
            if (submissionData.feedback) {
                feedbackTextarea.value = submissionData.feedback;
            }
        }

        const wasGraded = state === "Graded";
        saveBtn.textContent = wasGraded ? "Update grade" : "Save grade";
    }

    function updateMetaText() {
        if (!submissionData || !assignmentData) return;

        const parts = [];
        parts.push("ID " + submissionData.studentCardId);
        parts.push(submissionData.subjectName);
        parts.push(submissionData.assignmentName);

        if (submissionData.gradingState === "NotSubmitted") {
            parts.push("No submission");
            parts.push("Deadline passed " + formatDateTime(assignmentData.deadlineUtc));
        } else if (submissionData.submittedAtUtc) {
            parts.push("Submitted " + formatDateTime(submissionData.submittedAtUtc));
            const deadline = new Date(assignmentData.deadlineUtc);
            const submitted = new Date(submissionData.submittedAtUtc);
            parts.push(submitted > deadline ? "Late" : "On time");
        }

        metaText.textContent = parts.join(" \u00b7 ");
    }

    function renderAssignmentCard() {
        if (!assignmentData) return;
        assignmentSubject.textContent = submissionData ? submissionData.subjectName : "";
        assignmentDue.textContent = formatDateTime(assignmentData.deadlineUtc);
        assignmentMaxGrade.textContent = assignmentData.maxGrade.toString();
    }

    function renderSubmissionsSummary() {
        if (!submissionsSummary) return;
        assignmentSubmissions.textContent =
            submissionsSummary.submittedCount + " of " + submissionsSummary.totalStudents;
    }

    async function loadAllSubmissions() {
        let page = 1;
        const pageSize = 100;
        let hasMore = true;

        while (hasMore) {
            const response = await doctorApi.listSubmissions(assignmentIdParam, page, pageSize);

            if (page === 1) {
                submissionsSummary = response && response.summary ? response.summary : null;
            }

            if (response && Array.isArray(response.items) && response.items.length > 0) {
                allSubmissions = allSubmissions.concat(response.items);
            }

            if (
                !response ||
                response.page * response.pageSize >= response.totalCount ||
                !response.items ||
                response.items.length === 0
            ) {
                hasMore = false;
            } else {
                page += 1;
            }
        }

        currentStudentIndex = allSubmissions.findIndex(function (s) {
            return s.studentId === parseInt(studentIdParam, 10);
        });

        updateNavigation();
    }

    function updateNavigation() {
        const total = allSubmissions.length;
        navCounter.textContent = (currentStudentIndex + 1) + " of " + total;

        prevBtn.disabled = currentStudentIndex <= 0;
        prevBtn.setAttribute("aria-disabled", currentStudentIndex <= 0);

        nextBtn.disabled = currentStudentIndex >= total - 1;
        nextBtn.setAttribute("aria-disabled", currentStudentIndex >= total - 1);
    }

    function navigateToStudent(index) {
        if (index < 0 || index >= allSubmissions.length) return;
        const student = allSubmissions[index];
        const params = new URLSearchParams(window.location.search);
        params.set("student", student.studentId.toString());
        window.location.href = "./doctor-assignment-review.html?" + params.toString();
    }

    function validateGrade() {
        const value = gradeInput.value.trim().replace(",", ".");
        const num = parseFloat(value);

        if (value === "") {
            gradeError.textContent = "Grade is required.";
            gradeError.hidden = false;
            gradeInput.setAttribute("aria-describedby", "gradeHelper gradeError");
            return null;
        }

        if (isNaN(num)) {
            gradeError.textContent = "Grade must be a number.";
            gradeError.hidden = false;
            gradeInput.setAttribute("aria-describedby", "gradeHelper gradeError");
            return null;
        }

        if (num <= 0) {
            gradeError.textContent = "Grade must be greater than 0.";
            gradeError.hidden = false;
            gradeInput.setAttribute("aria-describedby", "gradeHelper gradeError");
            return null;
        }

        if (num > maxGrade) {
            gradeError.textContent = "Grade cannot exceed the maximum grade (" + maxGrade + ").";
            gradeError.hidden = false;
            gradeInput.setAttribute("aria-describedby", "gradeHelper gradeError");
            return null;
        }

        if (!/^\d+(\.\d{1,2})?$/.test(value)) {
            gradeError.textContent = "Grade can have at most 2 decimal places.";
            gradeError.hidden = false;
            gradeInput.setAttribute("aria-describedby", "gradeHelper gradeError");
            return null;
        }

        gradeError.hidden = true;
        gradeInput.setAttribute("aria-describedby", "gradeHelper");
        return num;
    }

    async function handleSave() {
        if (submissionData.gradingState === "NotSubmitted") return;

        const grade = validateGrade();
        if (grade === null) {
            gradeInput.focus();
            return;
        }

        const feedback = feedbackTextarea.value.trim();

        saveBtn.disabled = true;
        const originalText = saveBtn.textContent;
        saveBtn.textContent = "Saving...";

        try {
            const wasGraded = submissionData.gradingState === "Graded";
            await doctorApi.gradeSubmission(assignmentIdParam, submissionData.submissionId, {
                grade: grade,
                feedback: feedback || null,
            });

            assignmentSuccess.show({
                title: wasGraded ? "Grade updated" : "Grade saved",
                message: submissionData.studentName + "'s submission has been graded.",
                note: "Returning to the submissions...",
                duration: 1500,
                onDone: function () {
                    const detailParams = new URLSearchParams();
                    detailParams.set("assignment", assignmentIdParam);
                    const subjectId = resolvedSubjectId();
                    if (subjectId !== "") {
                        detailParams.set("subject", subjectId);
                    }
                    window.location.href = "./doctor-assignment-detail.html?" + detailParams.toString();
                },
            });
        } catch (err) {
            saveBtn.disabled = false;
            saveBtn.textContent = originalText;

            if (err.status === 401) {
                showNotice("Your session has expired. Redirecting to login...", false);
                setTimeout(function () {
                    window.location.href = "./index.html";
                }, 1200);
            } else if (err.status === 404) {
                showNotice(err.description || "Submission not found.", false);
            } else {
                showNotice(err.description || "Failed to save grade. Please try again.", false);
            }
        }
    }

    async function init() {
        if (!assignmentIdParam || !studentIdParam) {
            showNotice("Missing assignment or student ID.", false);
            addNoticeLink("./doctor-assignment-detail.html", "Back to assignments");
            return;
        }

        try {
            const [assignmentResp, submissionResp] = await Promise.all([
                doctorApi.getAssignment(assignmentIdParam),
                doctorApi.getStudentSubmission(assignmentIdParam, studentIdParam),
            ]);

            assignmentData = assignmentResp;
            submissionData = submissionResp;
            maxGrade = assignmentData.maxGrade;

            document.title = "Review submission | UniTask Doctor";

            bcSubject.textContent = submissionData.subjectName;
            bcAssignment.textContent = submissionData.assignmentName;
            eyebrow.textContent = submissionData.assignmentName.toUpperCase();
            studentNameEl.textContent = submissionData.studentName;

            const backParams = new URLSearchParams();
            backParams.set("assignment", assignmentIdParam);
            const backSubjectId = resolvedSubjectId();
            if (backSubjectId !== "") {
                backParams.set("subject", backSubjectId);
            }
            backLink.href = "./doctor-assignment-detail.html?" + backParams.toString();

            studentNameEl.textContent = submissionData.studentName;

            gradeSuffix.textContent = "/ " + maxGrade;
            maxGradeHelper.textContent = maxGrade;
            gradeInput.placeholder = "Enter grade";

            setGradingStateUI(submissionData.gradingState);
            updateMetaText();
            renderFileList(submissionData.files);
            renderAssignmentCard();

            await loadAllSubmissions();
            renderSubmissionsSummary();
        } catch (err) {
            if (err.status === 401) {
                showNotice("Your session has expired. Redirecting to login...", false);
                setTimeout(function () {
                    window.location.href = "./index.html";
                }, 1200);
            } else if (err.status === 404) {
                showNotice(err.description || "Assignment or student not found.", false);
                const detailParams = new URLSearchParams();
                detailParams.set("assignment", assignmentIdParam);
                const subjectId = resolvedSubjectId();
                if (subjectId !== "") {
                    detailParams.set("subject", subjectId);
                }
                addNoticeLink(
                    "./doctor-assignment-detail.html?" + detailParams.toString(),
                    "Back to submissions"
                );
            } else {
                showNotice(err.description || "Failed to load data. Please try again.", false);
            }
        }
    }

    cancelBtn.addEventListener("click", function () {
        if (document.referrer && document.referrer.includes("doctor-assignment-detail")) {
            history.back();
        } else {
            const detailParams = new URLSearchParams();
            detailParams.set("assignment", assignmentIdParam);
            const subjectId = resolvedSubjectId();
            if (subjectId !== "") {
                detailParams.set("subject", subjectId);
            }
            window.location.href = "./doctor-assignment-detail.html?" + detailParams.toString();
        }
    });

    saveBtn.addEventListener("click", handleSave);

    gradeInput.addEventListener("input", function () {
        if (!gradeError.hidden) {
            validateGrade();
        }
    });

    prevBtn.addEventListener("click", function () {
        if (currentStudentIndex > 0) {
            navigateToStudent(currentStudentIndex - 1);
        }
    });

    nextBtn.addEventListener("click", function () {
        if (currentStudentIndex < allSubmissions.length - 1) {
            navigateToStudent(currentStudentIndex + 1);
        }
    });

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();