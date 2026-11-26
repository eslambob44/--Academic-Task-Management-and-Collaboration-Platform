// /api/auth — password reset flow (no authentication required).

const authApi = {
    forgotPassword(email) {
        return apiRequest("/api/auth/forgot-password", {
            method: "POST",
            body: { email },
        });
    },

    verifyCode(email, code) {
        return apiRequest("/api/auth/verify-code", {
            method: "POST",
            body: { email, code },
        });
    },

    resetPassword(email, code, newPassword) {
        return apiRequest("/api/auth/reset-password", {
            method: "POST",
            body: { email, code, newPassword },
        });
    },
};
