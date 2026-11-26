// Token storage for the UniTask front-end.
// The token pair goes to localStorage when "Remember me" is checked and to
// sessionStorage otherwise, under the keys accessToken and refreshToken.
// The role is always kept in localStorage, under the key userRole, so a
// remembered session keeps its role in a new tab.

const TOKEN_KEYS = {
    access: "accessToken",
    refresh: "refreshToken",
    role: "userRole",
};

const TOKEN_KEY_LIST = [TOKEN_KEYS.access, TOKEN_KEYS.refresh];
const PROFILE_KEY = "profile";

function readToken(key) {
    return localStorage.getItem(key) || sessionStorage.getItem(key);
}

function clearTokens(storage) {
    TOKEN_KEY_LIST.forEach((key) => storage.removeItem(key));
}

// The storage that currently holds the token pair, or null when signed out.
function activeTokenStorage() {
    if (TOKEN_KEY_LIST.some((key) => localStorage.getItem(key) !== null)) {
        return localStorage;
    }

    if (TOKEN_KEY_LIST.some((key) => sessionStorage.getItem(key) !== null)) {
        return sessionStorage;
    }

    return null;
}

const tokenStore = {
    // Stores a TokenResponse from the backend. rememberMe decides where the
    // token pair lives; the role is always written to localStorage.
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

        clearTokens(other);

        target.setItem(TOKEN_KEYS.access, tokenResponse.accessToken);
        target.setItem(TOKEN_KEYS.refresh, tokenResponse.refreshToken);
        localStorage.setItem(TOKEN_KEYS.role, role);
        sessionStorage.removeItem(TOKEN_KEYS.role);
    },

    // Stores the signed-in role so api-core and the role guard can resolve it.
    setUserRole(role) {
        localStorage.setItem(TOKEN_KEYS.role, role);
        sessionStorage.removeItem(TOKEN_KEYS.role);
    },

    // Stores a rotated token pair in the storage that is already in use.
    update(tokenResponse) {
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

        const target = activeTokenStorage() || sessionStorage;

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
        return localStorage.getItem(TOKEN_KEYS.role);
    },

    isAuthenticated() {
        return Boolean(
            tokenStore.getAccessToken() && tokenStore.getRefreshToken()
        );
    },

    clear() {
        clearTokens(localStorage);
        clearTokens(sessionStorage);
        localStorage.removeItem(TOKEN_KEYS.role);
        sessionStorage.removeItem(TOKEN_KEYS.role);
        sessionStorage.removeItem(PROFILE_KEY);
    },
};
