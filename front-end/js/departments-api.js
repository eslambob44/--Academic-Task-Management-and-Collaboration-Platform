// /api/departements — department list (Admin or non-deleted Doctor token).
// The backend route is spelled "departements".

const departmentsApi = {
    getAll() {
        return apiRequest("/api/departements/departments");
    },
};
