document.addEventListener('DOMContentLoaded', () => {
    let currentRole = 'student';

    const PROFILE_LOADERS = {
        student: () => (typeof studentApi !== 'undefined' ? studentApi.getCurrent : null),
        doctor: () => (typeof doctorApi !== 'undefined' ? doctorApi.getCurrent : null),
        admin: () => (typeof adminApi !== 'undefined' ? adminApi.getCurrent : null),
    };

    // When a role and token pair are already stored, validate the profile and
    // continue to that role's overview page. Any failure leaves login untouched.
    async function restoreSession() {
        const role = tokenStore.getUserRole();

        if (!role || !tokenStore.isAuthenticated()) {
            return;
        }

        const resolve = PROFILE_LOADERS[role];
        const getCurrent = resolve ? resolve() : null;

        if (!getCurrent) {
            return;
        }

        try {
            const profile = await getCurrent();

            if (profile) {
                if (role === 'doctor') {
                    window.location.href = 'doctor-dashboard.html';
                } else {
                    window.location.href = `${role}-overview.html`;
                }
            }
        } catch {
            // Silent by design: a failed profile check keeps the login form.
        }
    }

    restoreSession();

    // 1. Role Tab Switching
    const roleTabs = document.querySelectorAll('.role-tab');
    const signupSection = document.getElementById('signupSection');

    roleTabs.forEach(tab => {
        tab.addEventListener('click', () => {
            roleTabs.forEach(t => t.classList.remove('active'));
            tab.classList.add('active');
            currentRole = tab.dataset.role;

            // Show Sign Up only for Student role as designed in Figma
            if (currentRole === 'student') {
                signupSection.style.display = 'flex';
            } else {
                signupSection.style.display = 'none';
            }
        });
    });

    // 2. Password Visibility Toggle
    const togglePasswordBtn = document.getElementById('togglePassword');
    const passwordInput = document.getElementById('password');

    togglePasswordBtn.addEventListener('click', () => {
        const type = passwordInput.getAttribute('type') === 'password' ? 'text' : 'password';
        passwordInput.setAttribute('type', type);
        togglePasswordBtn.textContent = type === 'password' ? '👁️' : '👁️‍🗨️';
    });

    // 3. Form Submission & API Call
    const loginForm = document.getElementById('loginForm');
    const errorDiv = document.getElementById('errorMessage');

    loginForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        errorDiv.style.display = 'none';
        errorDiv.textContent = '';

        const userNameOrEmail = document.getElementById('userNameOrEmail').value.trim();
        const password = passwordInput.value;
        const rememberMe = document.getElementById('rememberMe').checked;

        try {
            const response = await apiLogin(currentRole, { userNameOrEmail, password });

            if (response && response.accessToken) {
                // Remember me keeps the token pair in localStorage; the role
                // is always stored in localStorage.
                tokenStore.save(response, currentRole, rememberMe);

                alert(`Login successful as ${currentRole.toUpperCase()}!`);

                if (currentRole === 'admin') {
                    window.location.href = 'admin-overview.html';
                } else if (currentRole === 'doctor') {
                    window.location.href = 'doctor-dashboard.html';
                }
            }
        } catch (err) {
            errorDiv.textContent = err.description || 'Invalid credentials. Please try again.';
            errorDiv.style.display = 'block';
        }
    });
});
