// /api/doctor — login, logout and the signed-in doctor profile.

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
};
