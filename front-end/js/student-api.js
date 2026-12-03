// /api/student — registration, login, logout and the signed-in student profile.

const studentApi = {
    login(credentials) {
        return apiRequest("/api/student/login", {
            method: "POST",
            body: {
                userNameOrEmail: credentials.userNameOrEmail,
                password: credentials.password,
            },
        });
    },

    register(registrationData) {
        return apiRequest("/api/student/register", {
            method: "POST",
            body: {
                userName: registrationData.userName,
                email: registrationData.email,
                password: registrationData.password,
                studentCardId: registrationData.studentCardId,
                departmentId: registrationData.departmentId,
            },
        });
    },

    requestToJoin(subjectOwnerId) {
        return apiRequest("/api/student/subjects/request-to-join", {
            method: "POST",
            body: { subjectOwnerId },
        });
    },

    resendConfirmation(email) {
        return apiRequest("/api/student/resend-confirmation", {
            method: "POST",
            body: { email },
        });
    },

    getCurrent() {
        return apiRequestWithAuth("/api/student/current");
    },

    logout() {
        return apiRequest("/api/student/logout", {
            method: "POST",
            body: { refreshToken: tokenStore.getRefreshToken() },
        });
    },
};
