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
    return apiRequestWithAuth("/api/student/subjects/request-to-join", {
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

  changePassword(current, next) {
    return apiRequestWithAuth("/api/student/change-password", {
      method: "POST",
      body: {
        currentPassword: current,
        newPassword: next,
      },
    });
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

    return apiUpload(
      "/api/student/files",
      formData,
      tokenStore.getAccessToken(),
    );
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

    return apiUpload(
      `/api/student/assignments/${assignmentId}/files`,
      formData,
      tokenStore.getAccessToken(),
    );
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

  // --- Enrolled Subjects (Student) ---

  // List all enrolled subjects (subject offerings) with optional filters
  // params: { name?: string, departmentIds?: number[], status?: 'not-joined-yet' | 'requested' | 'joined' }
  listEnrolledSubjects(params = {}) {
    const query = new URLSearchParams();
    if (params.name) query.append("name", params.name);
    if (params.departmentIds && params.departmentIds.length > 0) {
      query.append("departmentIds", params.departmentIds.join(","));
    }
    if (params.status) query.append("status", params.status);
    const queryString = query.toString();
    return apiRequestWithAuth(
      `/api/student/enrolled-subjects${queryString ? "?" + queryString : ""}`,
    );
  },

  // --- Assignments (Student) ---

  // List assignments from accepted enrolled subjects with optional filters
  // params: { assignmentName?: string, enrolledSubjectId?: number, status?: 'ToDo' | 'Submitted' | 'Graded' }
  listAssignments(params = {}) {
    const query = new URLSearchParams();
    if (params.assignmentName)
      query.append("assignmentName", params.assignmentName);
    if (params.enrolledSubjectId)
      query.append("enrolledSubjectId", params.enrolledSubjectId.toString());
    if (params.status) query.append("status", params.status);
    const queryString = query.toString();
    return apiRequestWithAuth(
      `/api/student/assignments${queryString ? "?" + queryString : ""}`,
    );
  },

  // Get detailed assignment info for a specific assignment
  // assignmentId: number
  getAssignmentInfo(assignmentId) {
    return apiRequestWithAuth(`/api/student/assignments/${assignmentId}`);
  },

  // Get student submission state for an assignment
  // assignmentId: number
  getSubmissionState(assignmentId) {
    return apiRequestWithAuth(
      `/api/student/assignments/${assignmentId}/submission`,
    );
  },

  // Upload files for an assignment (multipart/form-data)
  // Creates a temporary upload session; call multiple times with same uploadId for multiple files
  // uploadId: GUID string (generated client-side)
  // assignmentId: number
  // file: File object
  uploadAssignmentFile(assignmentId, uploadId, file) {
    const formData = new FormData();
    formData.append("uploadId", uploadId);
    formData.append("file", file);

    return apiUpload(
      `/api/student/assignments/${assignmentId}/upload`,
      formData,
      tokenStore.getAccessToken(),
    );
  },

  // Submit an assignment using a previously created upload session
  // assignmentId: number
  // uploadId: string (GUID from uploadAssignmentFile calls)
  submitAssignment(assignmentId, uploadId) {
    return apiRequestWithAuth(
      `/api/student/assignments/${assignmentId}/submit`,
      {
        method: "POST",
        body: { uploadId },
      },
    );
  },

  // Edit an existing submission (add/remove files)
  // assignmentId: number
  // data: { uploadId?: string, fileIdsToRemove?: number[] }
  editSubmission(assignmentId, data) {
    return apiRequestWithAuth(
      `/api/student/assignments/${assignmentId}/submission`,
      {
        method: "PATCH",
        body: data,
      },
    );
  },
};
