// /api/subject-owners — member listing for a subject owner.
// Requires any authenticated account (not restricted to the Doctor role).

const subjectOwnersApi = {
    getMembers(subjectOwnerId) {
        return apiRequestWithAuth(`/api/subject-owners/${subjectOwnerId}/members`);
    },
};