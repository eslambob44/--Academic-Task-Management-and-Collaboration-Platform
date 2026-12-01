// /api/doctor — login, logout, profile, subject browsing/taking, member
// management, subject requests, accepted students and settings.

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
};
