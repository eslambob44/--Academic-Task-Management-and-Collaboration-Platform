document.addEventListener('DOMContentLoaded', () => {
    let currentRole = 'student';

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
                // always stays in sessionStorage
                tokenStore.save(response, currentRole, rememberMe);

                alert(`Login successful as ${currentRole.toUpperCase()}!`);
                // window.location.href = 'dashboard.html'; // Redirect when dashboard is ready
            }
        } catch (err) {
            errorDiv.textContent = err.description || 'Invalid credentials. Please try again.';
            errorDiv.style.display = 'block';
        }
    });
});
