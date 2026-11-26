// /api/departements — department list (requires an admin access token).
// The backend route is spelled "departements".

const departmentsApi = {
    getAll() {
        return apiRequestWithAuth("/api/departements/departments");
    },
};
