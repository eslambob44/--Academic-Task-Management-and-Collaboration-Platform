// /api/doctor — login, logout, profile, subject browsing/taking, member
// management, subject requests, accepted students, settings, and assignments.

// Builds a query string from a plain object, skipping null/undefined/"" values.
function buildQuery(params = {}) {
    const pairs = [];

    Object.keys(params).forEach((key) => {
        const value = params[key];

        if (value !== undefined && value !== null && value !== "") {
            pairs.push(`${encodeURIComponent(key)}=${encodeURIComponent(value)}`);
        }
    });

    return pairs.length > 0 ? `?${pairs.join("&")}` : "";
}

const doctorApi = {
    login(credentials) {
        return apiRequest("/api/doctor/login", {
            method: "POST",
            body: {
                userNameOrEmail: credentials.userNameOrEmail,
                password: credentials.password,
            },
        });
    },

    getCurrent() {
        return apiRequestWithAuth("/api/doctor/current");
    },

    logout() {
        return apiRequest("/api/doctor/logout", {
            method: "POST",
            body: { refreshToken: tokenStore.getRefreshToken() },
        });
    },

    // --- Subject browsing and taking ---

    listSubjects(filters = {}) {
        const query = buildQuery({
            name: filters.name,
            departmentId: filters.departmentId,
        });

        return apiRequestWithAuth(`/api/doctor/subjects${query}`);
    },

    takeSubject(subjectId) {
        return apiRequestWithAuth(`/api/doctor/subjects/${subjectId}/take`, {
            method: "POST",
        });
    },

    // --- Member search and add ---

    searchDoctorCandidates(subjectId, name) {
        const query = buildQuery({ name });

        return apiRequestWithAuth(
            `/api/doctor/subjects/${subjectId}/doctor-candidates${query}`,
        );
    },

    addDoctor(subjectId, { doctorId, role }) {
        return apiRequestWithAuth(`/api/doctor/subjects/${subjectId}/doctors`, {
            method: "POST",
            body: { doctorId, role },
        });
    },

    removeDoctorMember(subjectId, doctorId) {
        return apiRequestWithAuth(
            `/api/doctor/subjects/${subjectId}/doctors/${doctorId}`,
            { method: "DELETE" },
        );
    },

    searchLeaderCandidates(subjectId, search) {
        const query = buildQuery({ search });

        return apiRequestWithAuth(
            `/api/doctor/subjects/${subjectId}/leader-candidates${query}`,
        );
    },

    addLeader(subjectId, studentCardId) {
        return apiRequestWithAuth(`/api/doctor/subjects/${subjectId}/leaders`, {
            method: "POST",
            body: { studentCardId },
        });
    },

    removeLeader(subjectId, studentCardId) {
        return apiRequestWithAuth(
            `/api/doctor/subjects/${subjectId}/leaders/${encodeURIComponent(studentCardId)}`,
            { method: "DELETE" },
        );
    },

    // --- Enrolled subjects ---

    listEnrolledSubjects() {
        return apiRequestWithAuth("/api/doctor/subjects/enrolled");
    },

    // Enrolled subjects with their assignment count
    // [{ enrolledSubjectId, subjectName, assignmentCount }]
    listSubjectsWithAssignmentCounts() {
        return apiRequestWithAuth("/api/doctor/subjects/with-assignment-counts");
    },

    // --- Subject requests ---

    listPendingRequests() {
        return apiRequestWithAuth("/api/doctor/subjects/requests/pending");
    },

    acceptRequest(enrollmentId) {
        return apiRequestWithAuth(
            `/api/doctor/subjects/requests/${enrollmentId}/accept`,
            { method: "POST" },
        );
    },

    rejectRequest(enrollmentId) {
        return apiRequestWithAuth(
            `/api/doctor/subjects/requests/${enrollmentId}/reject`,
            { method: "POST" },
        );
    },

    acceptAllRequests() {
        return apiRequestWithAuth("/api/doctor/subjects/requests/accept-all", {
            method: "POST",
        });
    },

    // --- Accepted students (Option A when subjectOwnerId is given, else B) ---

    listAcceptedStudents(subjectOwnerId) {
        const path =
            subjectOwnerId !== undefined && subjectOwnerId !== null
                ? `/api/doctor/subjects/${subjectOwnerId}/students/accepted`
                : "/api/doctor/subjects/students/accepted";

        return apiRequestWithAuth(path);
    },

    // --- Settings ---

    changeName(userName) {
        return apiRequestWithAuth("/api/doctor/settings/name", {
            method: "PUT",
            body: { userName },
        });
    },

    changePassword(currentPassword, newPassword) {
        return apiRequestWithAuth("/api/doctor/settings/password", {
            method: "PUT",
            body: { currentPassword, newPassword },
        });
    },

    // --- Assignments ---

    // Upload one attachment file (multipart/form-data)
    // uploadId: GUID string (same for all files of one assignment)
    // enrolledSubjectId: number
    // file: File object
    uploadFile(uploadId, enrolledSubjectId, file) {
        const formData = new FormData();
        formData.append("uploadId", uploadId);
        formData.append("enrolledSubjectId", enrolledSubjectId.toString());
        formData.append("file", file);

        return apiUpload("/api/doctor/files", formData, tokenStore.getAccessToken());
    },

    // Create an assignment
    // data: { enrolledSubjectId, uploadId?, name, description?, submissionType, maxGrade, deadlineUtc }
    createAssignment(data) {
        return apiRequestWithAuth("/api/doctor/assignments", {
            method: "POST",
            body: data,
        });
    },

    // Edit an assignment
    // assignmentId: number
    // data: { description?, submissionType?, maxGrade?, deadlineUtc? }
    editAssignment(assignmentId, data) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}`, {
            method: "PUT",
            body: data,
        });
    },

    // Add a file to an existing assignment (multipart/form-data)
    // assignmentId: number
    // file: File object
    addFileToAssignment(assignmentId, file) {
        const formData = new FormData();
        formData.append("file", file);

        return apiUpload(`/api/doctor/assignments/${assignmentId}/files`, formData, tokenStore.getAccessToken());
    },

    // Remove a file from an assignment
    removeFileFromAssignment(assignmentId, fileId) {
        return apiRequestWithAuth(
            `/api/doctor/assignments/${assignmentId}/files/${fileId}`,
            { method: "DELETE" },
        );
    },

    // Read one assignment
    getAssignment(assignmentId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}`);
    },

    // List a subject's assignments
    // enrolledSubjectId: enrolled-subject id (not subject id)
    listAssignments(enrolledSubjectId) {
        return apiRequestWithAuth(`/api/doctor/subjects/${enrolledSubjectId}/assignments`);
    },

    // List submissions with offset pagination
    // assignmentId: number
    // page: number (>=1, default 1)
    // pageSize: number (1..100, default 20)
    listSubmissions(assignmentId, page = 1, pageSize = 20) {
        const query = buildQuery({ page, pageSize });
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/submissions${query}`);
    },

    // List submissions with keyset pagination
    // assignmentId: number
    // pageSize: number (1..100, default 20)
    // cursor: string (opaque token from previous response)
    listSubmissionsKeyset(assignmentId, pageSize = 20, cursor = null) {
        const query = buildQuery({ pageSize, cursor });
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/submissions/keyset${query}`);
    },

    // Read one submission by submission id
    getSubmission(assignmentId, submissionId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/submissions/${submissionId}`);
    },

    // Read one student's submission detail (works for "not submitted" too)
    getStudentSubmission(assignmentId, studentId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/students/${studentId}`);
    },

    // Grade a submission
    // assignmentId: number
    // submissionId: number
    // data: { grade: number, feedback?: string }
    gradeSubmission(assignmentId, submissionId, data) {
        return apiRequestWithAuth(
            `/api/doctor/assignments/${assignmentId}/submissions/${submissionId}/grade`,
            {
                method: "PUT",
                body: data,
            },
        );
    },

    // Download an assignment attachment
    // enrolledSubjectId: enrolled-subject id
    // fileId: number
    downloadAssignmentFile(enrolledSubjectId, fileId) {
        return apiDownload(
            `/api/doctor/subjects/${enrolledSubjectId}/files/${fileId}/download`,
            tokenStore.getAccessToken(),
        );
    },

    // Download a submission file
    // submissionId: number
    // fileId: number
    downloadSubmissionFile(submissionId, fileId) {
        return apiDownload(
            `/api/doctor/submissions/${submissionId}/files/${fileId}/download`,
            tokenStore.getAccessToken(),
        );
    },

    // Remove a file from a submission
    // submissionId: number
    // fileId: number
    removeFileFromSubmission(submissionId, fileId) {
        return apiRequestWithAuth(
            `/api/doctor/submissions/${submissionId}/files/${fileId}`,
            { method: "DELETE" },
        );
    },

    // Delete an assignment (soft delete)
    deleteAssignment(assignmentId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}`, {
            method: "DELETE",
        });
    },

    // Download an assignment report PDF (binary response)
    // assignmentId: number
    getAssignmentPdf(assignmentId) {
        return apiDownload(
            `/api/doctor/assignments/${assignmentId}/pdf`,
            tokenStore.getAccessToken(),
        );
    },

    // Download a subject report PDF (binary response)
    // enrolledSubjectId: number (enrolled-subject id, not subject id)
    getSubjectPdf(enrolledSubjectId) {
        return apiDownload(
            `/api/doctor/subjects/${enrolledSubjectId}/pdf`,
            tokenStore.getAccessToken(),
        );
    },

    // --- AI Grading ---

    // Get AI grading preference for an assignment
    getAiGradingPreference(assignmentId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/ai-grading`);
    },

    // Create or update AI grading preference for an assignment
    createOrUpdateAiGradingPreference(assignmentId, data) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/ai-grading`, {
            method: "POST",
            body: data,
        });
    },

    // Upload a model answer file for AI grading
    // assignmentId: number
    // file: File object
    uploadAiGradingFile(assignmentId, file) {
        const formData = new FormData();
        formData.append("file", file);
        return apiUpload(`/api/doctor/assignments/${assignmentId}/ai-grading/upload`, formData, tokenStore.getAccessToken());
    },

    // Start an AI grading job for an assignment
    startAiGradingJob(assignmentId) {
        return apiRequestWithAuth(`/api/doctor/assignments/${assignmentId}/ai-grading/start`, {
            method: "POST",
        });
    },

    // Download the AI grading model answer file for an assignment
    downloadAiGradingFile(assignmentId) {
        return apiDownload(`/api/doctor/assignments/${assignmentId}/ai-grading/download`, tokenStore.getAccessToken());
    },

    // Get AI grading job status
    getAiGradingJobStatus(jobId) {
        return apiRequestWithAuth(`/api/doctor/ai-grading/jobs/${jobId}`);
    },
};