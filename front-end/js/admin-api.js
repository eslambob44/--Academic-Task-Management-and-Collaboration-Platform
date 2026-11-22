// /api/admin — login, the signed-in admin profile and doctor management.
// Doctor management requires an admin access token.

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

    resendDoctorConfirmation(doctorId) {
        return apiRequestWithAuth(
            `/api/admin/doctors/${doctorId}/resend-confirmation`,
            { method: "POST" }
        );
    },
};
