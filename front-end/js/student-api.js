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

    // --- Assignments ---

    // Upload one attachment file as the subject leader (multipart/form-data)
    // uploadId: GUID string (same for all files of one assignment)
    // enrolledSubjectId: number
    // file: File object
    uploadFile(uploadId, enrolledSubjectId, file) {
        const formData = new FormData();
        formData.append("uploadId", uploadId);
        formData.append("enrolledSubjectId", enrolledSubjectId.toString());
        formData.append("file", file);

        return apiUpload("/api/student/files", formData, tokenStore.getAccessToken());
    },

    // Create an assignment as the subject leader
    // data: { enrolledSubjectId, uploadId?, name, description?, submissionType, maxGrade, deadlineUtc }
    createAssignment(data) {
        return apiRequestWithAuth("/api/student/assignments", {
            method: "POST",
            body: data,
        });
    },

    // Edit an assignment (subject leader)
    // assignmentId: number
    // data: { description?, submissionType?, maxGrade?, deadlineUtc? }
    editAssignment(assignmentId, data) {
        return apiRequestWithAuth(`/api/student/assignments/${assignmentId}`, {
            method: "PUT",
            body: data,
        });
    },

    // Add a file to an existing assignment (multipart/form-data)
    // assignmentId: number
    // file: File object
    addFileToAssignment(assignmentId, file) {
        const formData = new FormData();
        formData.append("file", file);

        return apiUpload(`/api/student/assignments/${assignmentId}/files`, formData, tokenStore.getAccessToken());
    },

    // Remove a file from an assignment
    removeFileFromAssignment(assignmentId, fileId) {
        return apiRequestWithAuth(
            `/api/student/assignments/${assignmentId}/files/${fileId}`,
            { method: "DELETE" },
        );
    },

    // Read one assignment (subject leader)
    getAssignment(assignmentId) {
        return apiRequestWithAuth(`/api/student/assignments/${assignmentId}`);
    },

    // Download an assignment attachment
    // enrolledSubjectId: enrolled-subject id
    // fileId: number
    downloadAssignmentFile(enrolledSubjectId, fileId) {
        return apiDownload(
            `/api/student/subjects/${enrolledSubjectId}/files/${fileId}/download`,
            tokenStore.getAccessToken(),
        );
    },

    // Download a submission file (student owns the submission)
    // submissionId: number
    // fileId: number
    downloadSubmissionFile(submissionId, fileId) {
        return apiDownload(
            `/api/student/submissions/${submissionId}/files/${fileId}/download`,
            tokenStore.getAccessToken(),
        );
    },
};