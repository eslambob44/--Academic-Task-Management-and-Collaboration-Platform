// Shared HTTP layer for the .NET backend.
// Every route-specific file (auth-api.js, student-api.js, doctor-api.js,
// admin-api.js, departments-api.js) builds on apiRequest / apiRequestWithAuth.

// API_BASE_URL is set by config.js (from meta tag or window.API_BASE_URL)
// Falls back to localhost if not configured
function getApiBaseUrl() {
    return (window.API_BASE_URL || "https://localhost:7062").replace(/\/$/, "");
}

const DEFAULT_ERROR_CODES = {
    400: "BadRequest",
    401: "Unauthorized",
    403: "Forbidden",
    404: "NotFound",
    429: "RateLimitExceeded",
};

const NETWORK_ERROR = {
    status: 500,
    errorCode: "NetworkError",
    description:
        "Unable to connect to the server. Please check if the backend is running.",
};

// Flattens ASP.NET Core ProblemDetails validation errors
// ({ errors: { Field: ["message"] } }) into one readable description.
function readValidationErrors(data) {
    if (!data || typeof data.errors !== "object" || data.errors === null) {
        return null;
    }

    const messages = [];

    Object.keys(data.errors).forEach((field) => {
        const value = data.errors[field];
        const list = Array.isArray(value) ? value : [value];

        list.forEach((message) => {
            if (typeof message === "string" && message.trim() !== "") {
                messages.push(message.trim());
            }
        });
    });

    return messages.length > 0 ? messages[0] : null;
}

function buildApiError(response, data, rawText) {
    const validationMessage = readValidationErrors(data);

    const description =
        validationMessage ||
        (data && typeof data.description === "string" && data.description) ||
        (data && typeof data.title === "string" && data.title) ||
        (rawText && rawText.trim() !== ""
            ? rawText.trim()
            : "The request failed. Please try again.");

    return {
        status: response.status,
        errorCode:
            (data && (data.errorCode || data.ErrorCode)) ||
            DEFAULT_ERROR_CODES[response.status] ||
            "RequestFailed",
        description: description,
    };
}

// Performs one request and normalizes every failure into
// { status, errorCode, description }.
async function apiRequest(path, options = {}) {
    const { method = "GET", body, accessToken, isFormData = false } = options;

    const headers = { Accept: "application/json" };

    if (body !== undefined && !isFormData) {
        headers["Content-Type"] = "application/json";
    }

    if (accessToken) {
        headers["Authorization"] = `Bearer ${accessToken}`;
    }

    let response;

    try {
        const requestBody = isFormData ? body : (body === undefined ? undefined : JSON.stringify(body));
        response = await fetch(`${getApiBaseUrl()}${path}`, {
            method,
            headers,
            body: requestBody,
        });
    } catch {
        throw { ...NETWORK_ERROR };
    }

    let rawText = "";

    try {
        rawText = await response.text();
    } catch {
        rawText = "";
    }

    let data = null;

    if (rawText.trim() !== "") {
        try {
            data = JSON.parse(rawText);
        } catch {
            data = null;
        }
    }

    if (!response.ok) {
        throw buildApiError(response, data, rawText);
    }

    return data;
}

// Refreshes the token pair. The token itself identifies the user, so the role
// only decides which refresh route is called.
let refreshInFlight = null;

async function apiRefresh() {
    const refreshToken = tokenStore.getRefreshToken();
    const role = tokenStore.getUserRole();

    if (!refreshToken || !role) {
        return null;
    }

    if (!refreshInFlight) {
        refreshInFlight = apiRequest(`/api/${role}/refresh`, {
            method: "POST",
            body: { refreshToken },
        })
            .then((tokenResponse) => {
                tokenStore.update(tokenResponse);
                return tokenResponse.accessToken;
            })
            .finally(() => {
                refreshInFlight = null;
            });
    }

    return refreshInFlight;
}

// Performs an authenticated request. On a 401 it refreshes the pair once and
// retries the original request once. When the refresh fails the stored tokens
// are cleared and a 401 is thrown.
async function apiRequestWithAuth(path, options = {}) {
    const accessToken = tokenStore.getAccessToken();

    if (!accessToken) {
        throw {
            status: 401,
            errorCode: "NotAuthenticated",
            description: "You are not signed in.",
        };
    }

    try {
        return await apiRequest(path, { ...options, accessToken });
    } catch (error) {
        if (error.status !== 401) {
            throw error;
        }
    }

    let refreshedAccessToken = null;

    try {
        refreshedAccessToken = await apiRefresh();
    } catch {
        refreshedAccessToken = null;
    }

    if (!refreshedAccessToken) {
        tokenStore.clear();
        throw {
            status: 401,
            errorCode: "SessionExpired",
            description: "Your session has expired. Please sign in again.",
        };
    }

    try {
        return await apiRequest(path, {
            ...options,
            accessToken: refreshedAccessToken,
        });
    } catch (error) {
        if (error.status === 401) {
            tokenStore.clear();
            throw {
                status: 401,
                errorCode: "SessionExpired",
                description: "Your session has expired. Please sign in again.",
            };
        }

        throw error;
    }
}

// Single entry point for login; forwards to the matching route module.
const LOGIN_HANDLERS = {
    student: () => (typeof studentApi !== "undefined" ? studentApi.login : null),
    doctor: () => (typeof doctorApi !== "undefined" ? doctorApi.login : null),
    admin: () => (typeof adminApi !== "undefined" ? adminApi.login : null),
};

async function apiLogin(role, credentials) {
    const resolve = LOGIN_HANDLERS[role];

    if (!resolve) {
        throw {
            status: 400,
            errorCode: "InvalidRole",
            description: "Unknown role.",
        };
    }

    const login = resolve();

    if (!login) {
        throw {
            status: 500,
            errorCode: "LoginUnavailable",
            description: `The ${role} API script is not loaded on this page.`,
        };
    }

    return login(credentials);
}

// Single entry point for logout; forwards to the matching route module.
const LOGOUT_HANDLERS = {
    student: () => (typeof studentApi !== "undefined" ? studentApi.logout : null),
    doctor: () => (typeof doctorApi !== "undefined" ? doctorApi.logout : null),
    admin: () => (typeof adminApi !== "undefined" ? adminApi.logout : null),
};

async function apiLogout(role) {
    const resolve = LOGOUT_HANDLERS[role];

    if (!resolve) {
        throw {
            status: 400,
            errorCode: "InvalidRole",
            description: "Unknown role.",
        };
    }

    const logout = resolve();

    if (!logout) {
        throw {
            status: 500,
            errorCode: "LogoutUnavailable",
            description: `The ${role} API script is not loaded on this page.`,
        };
    }

    return logout();
}

// Performs a multipart/form-data upload and returns parsed JSON.
async function apiUpload(path, formData, accessToken) {
    const headers = { Accept: "application/json" };

    if (accessToken) {
        headers["Authorization"] = `Bearer ${accessToken}`;
    }

    let response;
    try {
        response = await fetch(`${getApiBaseUrl()}${path}`, {
            method: "POST",
            headers,
            body: formData,
        });
    } catch {
        throw { ...NETWORK_ERROR };
    }

    let rawText = "";
    try {
        rawText = await response.text();
    } catch {
        rawText = "";
    }

    let data = null;
    if (rawText.trim() !== "") {
        try {
            data = JSON.parse(rawText);
        } catch {
            data = null;
        }
    }

    if (!response.ok) {
        throw buildApiError(response, data, rawText);
    }

    return data;
}

// Downloads a file (binary response). Returns a blob and the suggested filename.
async function apiDownload(path, accessToken) {
    const headers = {};

    if (accessToken) {
        headers["Authorization"] = `Bearer ${accessToken}`;
    }

    let response;
    try {
        response = await fetch(`${getApiBaseUrl()}${path}`, {
            method: "GET",
            headers,
        });
    } catch {
        throw { ...NETWORK_ERROR };
    }

    if (!response.ok) {
        let rawText = "";
        let data = null;
        try {
            rawText = await response.text();
            if (rawText.trim() !== "") {
                data = JSON.parse(rawText);
            }
        } catch {
            data = null;
        }
        throw buildApiError(response, data, rawText);
    }

    const blob = await response.blob();
    const contentDisposition = response.headers.get("Content-Disposition");
    let filename = "download";
    if (contentDisposition) {
        const match = contentDisposition.match(/filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/);
        if (match && match[1]) {
            filename = match[1].replace(/['"]/g, "");
        }
    }

    return { blob, filename };
}
