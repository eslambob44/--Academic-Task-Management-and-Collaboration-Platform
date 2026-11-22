// /api/doctor — login and the signed-in doctor profile.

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
};
