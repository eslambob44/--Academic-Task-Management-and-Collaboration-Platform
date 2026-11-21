// API Service Layer for .NET Backend

const API_BASE_URL = "https://localhost:7062";

async function apiLogin(role, credentials) {
  const url = `${API_BASE_URL}/api/${role}/login`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify(credentials),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "LoginFailed",
        description: data.description || "An error occurred during login.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description:
        "Unable to connect to the server. Please check if the backend is running.",
    };
  }
}

async function apiRegister(registrationData) {
  const url = `${API_BASE_URL}/api/student/register`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify(registrationData),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "RegistrationFailed",
        description:
          data.description || "An error occurred during registration.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description: "Unable to connect to the server.",
    };
  }
}

async function apiResendConfirmation(email) {
  const url = `${API_BASE_URL}/api/student/resend-confirmation`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify({ email }),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "ResendFailed",
        description: data.description || "Could not resend confirmation email.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description: "Unable to connect to the server.",
    };
  }
}

async function apiForgotPassword(email) {
  const url = `${API_BASE_URL}/api/auth/forgot-password`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify({ email }),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "ForgotPasswordFailed",
        description: data.description || "An error occurred while requesting password reset.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description: "Unable to connect to the server.",
    };
  }
}

async function apiVerifyCode(email, code) {
  const url = `${API_BASE_URL}/api/auth/verify-code`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify({ email, code }),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "VerifyCodeFailed",
        description: data.description || "The verification code is invalid or has expired.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description: "Unable to connect to the server.",
    };
  }
}

async function apiResetPassword(email, code, newPassword) {
  const url = `${API_BASE_URL}/api/auth/reset-password`;

  try {
    const response = await fetch(url, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
      },
      body: JSON.stringify({ email, code, newPassword }),
    });

    const data = await response.json();

    if (!response.ok) {
      throw {
        status: response.status,
        errorCode: data.errorCode || "ResetPasswordFailed",
        description: data.description || "Failed to reset password.",
      };
    }

    return data;
  } catch (error) {
    if (error.status) {
      throw error;
    }
    throw {
      status: 500,
      errorCode: "NetworkError",
      description: "Unable to connect to the server.",
    };
  }
}
