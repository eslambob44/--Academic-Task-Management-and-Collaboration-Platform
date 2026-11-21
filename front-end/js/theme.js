// Global theme controller (Light / Dark mode)
// Explicit user choice is stored in localStorage under "theme".
// With no stored choice, the OS preference (prefers-color-scheme) is used.

(function () {
    const STORAGE_KEY = 'theme';
    const root = document.documentElement;

    function getStoredTheme() {
        try {
            const value = localStorage.getItem(STORAGE_KEY);
            return value === 'dark' || value === 'light' ? value : null;
        } catch (e) {
            return null;
        }
    }

    function prefersDark() {
        return (
            typeof window.matchMedia === 'function' &&
            window.matchMedia('(prefers-color-scheme: dark)').matches
        );
    }

    function currentTheme() {
        return getStoredTheme() || (prefersDark() ? 'dark' : 'light');
    }

    function applyTheme(theme) {
        root.classList.toggle('dark', theme === 'dark');
    }

    function updateToggleUI(theme) {
        const themeIcon = document.getElementById('themeIcon');
        const themeLabel = document.getElementById('themeLabel');
        if (!themeIcon || !themeLabel) return;

        if (theme === 'dark') {
            themeIcon.textContent = '☀️';
            themeLabel.textContent = 'Light mode';
        } else {
            themeIcon.textContent = '🌙';
            themeLabel.textContent = 'Dark mode';
        }
    }

    // Applied as soon as this script runs, so the first paint already has
    // the right theme and the page never flashes in the wrong mode.
    applyTheme(currentTheme());

    document.addEventListener('DOMContentLoaded', () => {
        const theme = currentTheme();
        applyTheme(theme);
        updateToggleUI(theme);

        const themeToggleBtn = document.getElementById('themeToggleBtn');
        if (!themeToggleBtn) return;

        themeToggleBtn.addEventListener('click', () => {
            const nextTheme = currentTheme() === 'dark' ? 'light' : 'dark';

            try {
                localStorage.setItem(STORAGE_KEY, nextTheme);
            } catch (e) {
                // Storage unavailable: the theme still switches for this page.
            }

            applyTheme(nextTheme);
            updateToggleUI(nextTheme);
        });
    });
})();
