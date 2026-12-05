document.addEventListener('DOMContentLoaded', () => {
    // Password Visibility Toggles
    const togglePassword = document.getElementById('togglePassword');
    const passwordInput = document.getElementById('password');
    if (togglePassword && passwordInput) {
        togglePassword.addEventListener('click', () => {
            const type = passwordInput.getAttribute('type') === 'password' ? 'text' : 'password';
            passwordInput.setAttribute('type', type);
            togglePassword.textContent = type === 'password' ? '👁️' : '👁️‍🗨️';
        });
    }

    const toggleConfirmPassword = document.getElementById('toggleConfirmPassword');
    const confirmPasswordInput = document.getElementById('confirmPassword');
    if (toggleConfirmPassword && confirmPasswordInput) {
        toggleConfirmPassword.addEventListener('click', () => {
            const type = confirmPasswordInput.getAttribute('type') === 'password' ? 'text' : 'password';
            confirmPasswordInput.setAttribute('type', type);
            toggleConfirmPassword.textContent = type === 'password' ? '👁️' : '👁️‍🗨️';
        });
    }

    // Password Strength Meter Logic
    const strengthBarFill = document.getElementById('strengthBarFill');
    const strengthText = document.getElementById('strengthText');

    if (passwordInput && strengthBarFill && strengthText) {
        passwordInput.addEventListener('input', () => {
            const val = passwordInput.value;
            let score = 0;

            if (val.length >= 10) score++;
            if (/[A-Z]/.test(val)) score++;
            if (/[a-z]/.test(val)) score++;
            if (/[0-9]/.test(val)) score++;
            if (/[^a-zA-Z0-9]/.test(val)) score++;

            let percentage = (score / 5) * 100;
            let color = '#dc2626';
            let label = 'Weak';

            if (score <= 1) {
                color = '#dc2626'; // Red
                label = 'Weak';
            } else if (score === 2 || score === 3) {
                color = '#f59e0b'; // Amber
                label = 'Fair';
            } else if (score === 4) {
                color = '#3b82f6'; // Blue
                label = 'Good';
            } else if (score === 5) {
                color = '#10b981'; // Green
                label = 'Strong';
            }

            if (val.length === 0) {
                percentage = 0;
                label = 'Password strength';
                color = 'transparent';
            }

            strengthBarFill.style.width = `${percentage}%`;
            strengthBarFill.style.backgroundColor = color;
            strengthText.textContent = label;
            strengthText.style.color = color !== 'transparent' ? color : 'var(--text-secondary)';
        });
    }

    // Load departments for the dropdown
    const departmentSelect = document.getElementById('departmentId');
    loadDepartments();

    async function loadDepartments() {
        try {
            const departments = await departmentsApi.getAll();
            if (Array.isArray(departments)) {
                departments.forEach(dept => {
                    const option = document.createElement('option');
                    option.value = dept.id;
                    option.textContent = dept.name;
                    departmentSelect.appendChild(option);
                });
            }
        } catch (err) {
            console.error('Failed to load departments:', err);
            // Keep the default "Select your department" option if loading fails
        }
    }

    // Registration Form Handling
    const registerForm = document.getElementById('registerForm');
    const errorDiv = document.getElementById('errorMessage');
    const formContainer = document.getElementById('formContainer');
    const verificationContainer = document.getElementById('verificationContainer');
    const sentEmailSpan = document.getElementById('sentEmail');
    const resendBtn = document.getElementById('resendBtn');

    let registeredEmail = '';

    registerForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        errorDiv.style.display = 'none';
        errorDiv.textContent = '';

        const userName = document.getElementById('fullName').value.trim();
        const email = document.getElementById('email').value.trim();
        const password = passwordInput.value;
        const confirmPassword = confirmPasswordInput.value;
        const studentCardId = document.getElementById('studentCardId').value.trim();
        const departmentId = departmentSelect.value;

        // 1. Validate Username (must contain at least one uppercase and one lowercase letter per backend clsUserNameValidator)
        const hasUpper = /[A-Z]/.test(userName);
        const hasLower = /[a-z]/.test(userName);
        if (!hasUpper || !hasLower) {
            errorDiv.textContent = 'Full Name must contain at least one uppercase and one lowercase letter.';
            errorDiv.style.display = 'block';
            return;
        }

        // 2. Validate Password (matches backend Identity requirements: 10+ chars, upper, lower, digit, special char)
        if (password.length < 10) {
            errorDiv.textContent = 'Password must be at least 10 characters long.';
            errorDiv.style.display = 'block';
            return;
        }
        if (!/[A-Z]/.test(password)) {
            errorDiv.textContent = 'Password must contain at least one uppercase letter.';
            errorDiv.style.display = 'block';
            return;
        }
        if (!/[a-z]/.test(password)) {
            errorDiv.textContent = 'Password must contain at least one lowercase letter.';
            errorDiv.style.display = 'block';
            return;
        }
        if (!/[0-9]/.test(password)) {
            errorDiv.textContent = 'Password must contain at least one digit.';
            errorDiv.style.display = 'block';
            return;
        }
        if (!/[^a-zA-Z0-9]/.test(password)) {
            errorDiv.textContent = 'Password must contain at least one special character.';
            errorDiv.style.display = 'block';
            return;
        }

        // 3. Confirm password match
        if (password !== confirmPassword) {
            errorDiv.textContent = 'Passwords do not match.';
            errorDiv.style.display = 'block';
            return;
        }

        // 4. Validate Student Card ID (exactly 9 digits per backend)
        if (!/^[0-9]{9}$/.test(studentCardId)) {
            errorDiv.textContent = 'Student Card ID must be exactly 9 digits.';
            errorDiv.style.display = 'block';
            return;
        }

        // 5. Validate Department selection
        if (!departmentId) {
            errorDiv.textContent = 'Please select a department.';
            errorDiv.style.display = 'block';
            return;
        }

        try {
            registeredEmail = email;
            await studentApi.register({ userName, email, password, studentCardId, departmentId: parseInt(departmentId, 10) });

            // Switch to verification sent view
            formContainer.style.display = 'none';
            sentEmailSpan.textContent = email;
            verificationContainer.style.display = 'block';
        } catch (err) {
            errorDiv.textContent = err.description || 'Registration failed. Please check your details.';
            errorDiv.style.display = 'block';
        }
    });

    resendBtn.addEventListener('click', async () => {
        if (!registeredEmail) return;

        try {
            await studentApi.resendConfirmation(registeredEmail);
            alert('A new confirmation link has been sent to your email.');
        } catch (err) {
            alert(err.description || 'Failed to resend confirmation email.');
        }
    });
});
