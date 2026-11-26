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
            },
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
