// Token storage for the UniTask front-end.
// The token pair is written to localStorage when "Remember me" is checked and to
// sessionStorage otherwise, under the same keys login.js used before
// (accessToken, refreshToken, userRole).
// Readers check localStorage first, then sessionStorage.

const TOKEN_KEYS = {
    access: "accessToken",
    refresh: "refreshToken",
    role: "userRole",
};

const TOKEN_KEY_LIST = [TOKEN_KEYS.access, TOKEN_KEYS.refresh, TOKEN_KEYS.role];

function readToken(key) {
    return localStorage.getItem(key) || sessionStorage.getItem(key);
}

function clearStorage(storage) {
    TOKEN_KEY_LIST.forEach((key) => storage.removeItem(key));
}

// The storage that currently holds the tokens, or null when signed out.
function activeStorage() {
    if (TOKEN_KEY_LIST.some((key) => localStorage.getItem(key) !== null)) {
        return localStorage;
    }

    if (TOKEN_KEY_LIST.some((key) => sessionStorage.getItem(key) !== null)) {
        return sessionStorage;
    }

    return null;
}

const tokenStore = {
    // Stores a TokenResponse from the backend. rememberMe picks the storage.
    save(tokenResponse, role, rememberMe) {
        if (
            !tokenResponse ||
            !tokenResponse.accessToken ||
            !tokenResponse.refreshToken
        ) {
            throw {
                status: 500,
                errorCode: "InvalidTokenResponse",
                description: "The server did not return a valid token pair.",
            };
        }

        const target = rememberMe ? localStorage : sessionStorage;
        const other = rememberMe ? sessionStorage : localStorage;

        clearStorage(other);

        target.setItem(TOKEN_KEYS.access, tokenResponse.accessToken);
        target.setItem(TOKEN_KEYS.refresh, tokenResponse.refreshToken);
        target.setItem(TOKEN_KEYS.role, role);
    },

    // Stores a rotated token pair in the storage that is already in use.
    update(tokenResponse) {
        const target = activeStorage() || localStorage;

        if (
            !tokenResponse ||
            !tokenResponse.accessToken ||
            !tokenResponse.refreshToken
        ) {
            throw {
                status: 500,
                errorCode: "InvalidTokenResponse",
                description: "The server did not return a valid token pair.",
            };
        }

        target.setItem(TOKEN_KEYS.access, tokenResponse.accessToken);
        target.setItem(TOKEN_KEYS.refresh, tokenResponse.refreshToken);
    },

    getAccessToken() {
        return readToken(TOKEN_KEYS.access);
    },

    getRefreshToken() {
        return readToken(TOKEN_KEYS.refresh);
    },

    getUserRole() {
        return readToken(TOKEN_KEYS.role);
    },

    isAuthenticated() {
        return Boolean(
            tokenStore.getAccessToken() && tokenStore.getRefreshToken()
        );
    },

    clear() {
        clearStorage(localStorage);
        clearStorage(sessionStorage);
    },
};
