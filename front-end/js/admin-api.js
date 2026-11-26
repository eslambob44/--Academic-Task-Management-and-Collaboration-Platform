// /api/admin — login, logout, profile, doctor management, subjects and account settings.
// Doctor/subject/account management requires an admin access token.

const adminApi = {
    login(credentials) {
        return apiRequest("/api/admin/login", {
            method: "POST",
            body: {
                userNameOrEmail: credentials.userNameOrEmail,
                password: credentials.password,
            },
        });
    },

    getCurrent() {
        return apiRequestWithAuth("/api/admin/current");
    },

    addDoctor(doctorData) {
        return apiRequestWithAuth("/api/admin/doctors", {
            method: "POST",
            body: {
                userName: doctorData.userName,
                email: doctorData.email,
                password: doctorData.password,
                departmentId: doctorData.departmentId,
            },
        });
    },

    listDoctors() {
        return apiRequestWithAuth("/api/admin/doctors");
    },

    updateDoctor(doctorId, doctorData) {
        return apiRequestWithAuth(`/api/admin/doctors/${doctorId}`, {
            method: "PUT",
            body: {
                userName: doctorData.userName,
                email: doctorData.email,
                departmentId: doctorData.departmentId,
            },
        });
    },

    deleteDoctor(doctorId) {
        return apiRequestWithAuth(`/api/admin/doctors/${doctorId}`, {
            method: "DELETE",
        });
    },

    resendDoctorConfirmation(doctorId) {
        return apiRequestWithAuth(
            `/api/admin/doctors/${doctorId}/resend-confirmation`,
            { method: "POST" }
        );
    },

    listSubjects() {
        return apiRequestWithAuth("/api/admin/subjects");
    },

    addSubject(subjectData) {
        return apiRequestWithAuth("/api/admin/subjects", {
            method: "POST",
            body: {
                name: subjectData.name,
                departmentIds: subjectData.departmentIds,
                isOpen: Boolean(subjectData.isOpen),
            },
        });
    },

    updateSubject(subjectId, subjectData) {
        return apiRequestWithAuth(`/api/admin/subjects/${subjectId}`, {
            method: "PUT",
            body: {
                name: subjectData.name,
                departmentIds: subjectData.departmentIds,
                isOpen: Boolean(subjectData.isOpen),
            },
        });
    },

    deleteSubject(subjectId) {
        return apiRequestWithAuth(`/api/admin/subjects/${subjectId}`, {
            method: "DELETE",
        });
    },

    changePassword(passwords) {
        return apiRequestWithAuth("/api/admin/change-password", {
            method: "POST",
            body: {
                currentPassword: passwords.currentPassword,
                newPassword: passwords.newPassword,
            },
        });
    },

    logout() {
        return apiRequest("/api/admin/logout", {
            method: "POST",
            body: { refreshToken: tokenStore.getRefreshToken() },
        });
    },
};
