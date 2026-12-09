document.addEventListener('DOMContentLoaded', () => {
    // Steps containers
    const stepRequest = document.getElementById('stepRequest');
    const stepVerify = document.getElementById('stepVerify');
    const stepReset = document.getElementById('stepReset');
    const stepSuccess = document.getElementById('stepSuccess');
    const errorDiv = document.getElementById('errorMessage');

    // Inputs & Buttons
    const forgotForm = document.getElementById('forgotForm');
    const resetEmailInput = document.getElementById('resetEmail');
    const displayEmailSpan = document.getElementById('displayEmail');

    const verifyForm = document.getElementById('verifyForm');
    const otpInputs = document.querySelectorAll('.otp-input');
    const resendCodeBtn = document.getElementById('resendCodeBtn');
    const countdownTimer = document.getElementById('countdownTimer');

    const resetForm = document.getElementById('resetForm');
    const newPasswordInput = document.getElementById('newPassword');
    const confirmNewPasswordInput = document.getElementById('confirmNewPassword');
    const toggleNewPassword = document.getElementById('toggleNewPassword');
    const strengthBarFill = document.getElementById('strengthBarFill');
    const strengthText = document.getElementById('strengthText');

    let currentEmail = '';
    let countdownInterval = null;

    function showError(msg) {
        errorDiv.textContent = msg;
        errorDiv.style.display = 'block';
    }

    function clearError() {
        errorDiv.textContent = '';
        errorDiv.style.display = 'none';
    }

    // OTP Inputs Auto-Navigation & Paste
    if (otpInputs.length > 0) {
        otpInputs.forEach((input, index) => {
            input.addEventListener('input', (e) => {
                const val = e.target.value;
                if (val && /^[0-9]$/.test(val)) {
                    input.value = val;
                    if (index < otpInputs.length - 1) {
                        otpInputs[index + 1].focus();
                    }
                } else {
                    input.value = '';
                }
            });

            input.addEventListener('keydown', (e) => {
                if (e.key === 'Backspace') {
                    if (input.value === '' && index > 0) {
                        otpInputs[index - 1].focus();
                        otpInputs[index - 1].value = '';
                    } else {
                        input.value = '';
                    }
                    e.preventDefault();
                }
            });

            input.addEventListener('paste', (e) => {
                e.preventDefault();
                const pasteData = e.clipboardData.getData('text').trim();
                if (/^\d{6}$/.test(pasteData)) {
                    otpInputs.forEach((inp, idx) => {
                        inp.value = pasteData[idx];
                    });
                    otpInputs[otpInputs.length - 1].focus();
                }
            });
        });
    }

    // Countdown Timer for Resend
    function startResendCountdown(durationSeconds = 60) {
        let timeLeft = durationSeconds;
        resendCodeBtn.disabled = true;
        resendCodeBtn.style.color = 'var(--text-disabled, #94a3b8)';
        resendCodeBtn.style.cursor = 'not-allowed';

        if (countdownInterval) clearInterval(countdownInterval);

        countdownInterval = setInterval(() => {
            if (timeLeft <= 0) {
                clearInterval(countdownInterval);
                countdownTimer.textContent = 'Resend available · 00:00';
                resendCodeBtn.disabled = false;
                resendCodeBtn.style.color = 'var(--interactive-primary, #2563eb)';
                resendCodeBtn.style.cursor = 'pointer';
            } else {
                timeLeft--;
                const mins = String(Math.floor(timeLeft / 60)).padStart(2, '0');
                const secs = String(timeLeft % 60).padStart(2, '0');
                countdownTimer.textContent = `Resend code in ${mins}:${secs}`;
            }
        }, 1000);
    }

    // Password Visibility Toggle
    if (toggleNewPassword && newPasswordInput) {
        toggleNewPassword.addEventListener('click', () => {
            const type = newPasswordInput.getAttribute('type') === 'password' ? 'text' : 'password';
            newPasswordInput.setAttribute('type', type);
            toggleNewPassword.textContent = type === 'password' ? '👁️' : '👁️‍🗨️';
        });
    }

    // Password Strength Meter
    if (newPasswordInput && strengthBarFill && strengthText) {
        newPasswordInput.addEventListener('input', () => {
            const val = newPasswordInput.value;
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
                color = '#dc2626';
                label = 'Weak';
            } else if (score === 2 || score === 3) {
                color = '#f59e0b';
                label = 'Fair';
            } else if (score === 4) {
                color = '#3b82f6';
                label = 'Good';
            } else if (score === 5) {
                color = '#10b981';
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

    // Step 1: Request Password Reset
    forgotForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        clearError();

        const email = resetEmailInput.value.trim();
        try {
            await authApi.forgotPassword(email);
            currentEmail = email;
            displayEmailSpan.textContent = email;

            stepRequest.style.display = 'none';
            stepVerify.style.display = 'block';
            startResendCountdown(60);
            if (otpInputs.length > 0) otpInputs[0].focus();
        } catch (err) {
            showError(err.description || 'Failed to send password reset request.');
        }
    });

    // Step 2: Verify Code
    verifyForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        clearError();

        let code = '';
        otpInputs.forEach(inp => code += inp.value);

        if (code.length < 6) {
            showError('Please enter the complete 6-digit verification code.');
            return;
        }

        try {
            await authApi.verifyCode(currentEmail, code);

            stepVerify.style.display = 'none';
            stepReset.style.display = 'block';
        } catch (err) {
            showError(err.description || 'The code is invalid or has expired.');
        }
    });

    // Resend Code Handler
    resendCodeBtn.addEventListener('click', async () => {
        if (resendCodeBtn.disabled) return;
        clearError();
        try {
            await authApi.forgotPassword(currentEmail);
            alert('A new reset code has been sent to your email.');
            startResendCountdown(60);
        } catch (err) {
            if (err.status === 429) {
                showError('Please wait before requesting a new code (cooldown active).');
            } else {
                showError(err.description || 'Failed to resend code.');
            }
        }
    });

    // Step 3: Reset Password
    resetForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        clearError();

        const password = newPasswordInput.value;
        const confirmPassword = confirmNewPasswordInput.value;

        // Password policy checks
        if (password.length < 10) {
            showError('Password must be at least 10 characters long.');
            return;
        }
        if (!/[A-Z]/.test(password) || !/[a-z]/.test(password) || !/[0-9]/.test(password) || !/[^a-zA-Z0-9]/.test(password)) {
            showError('Password must contain uppercase, lowercase, digit, and special character.');
            return;
        }
        if (password !== confirmPassword) {
            showError('Passwords do not match.');
            return;
        }

        let code = '';
        otpInputs.forEach(inp => code += inp.value);

        try {
            await authApi.resetPassword(currentEmail, code, password);

            stepReset.style.display = 'none';
            stepSuccess.style.display = 'block';
        } catch (err) {
            showError(err.description || 'Failed to reset password.');
        }
    });
});
