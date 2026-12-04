// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// ── Light/dark theme toggle. The initial theme is applied by the inline script in
// Pages/Shared/_Layout.cshtml's <head> (to avoid a light flash); this only handles the navbar
// button and keeps following the OS setting until the user picks a theme explicitly.
(function () {
    const STORAGE_KEY = 'atr-theme';
    const root = document.documentElement;
    const button = document.getElementById('themeToggle');

    function savedTheme() {
        try { return localStorage.getItem(STORAGE_KEY); } catch (e) { return null; }
    }

    function updateButton(theme) {
        if (!button) return;
        const next = theme === 'dark' ? 'light' : 'dark';
        const label = 'Switch to ' + next + ' mode';
        button.title = label;
        button.setAttribute('aria-label', label);
        button.innerHTML = theme === 'dark' ? '<i class="bi bi-sun"></i>' : '<i class="bi bi-moon-stars"></i>';
    }

    function apply(theme) {
        root.setAttribute('data-bs-theme', theme);
        updateButton(theme);
    }

    updateButton(root.getAttribute('data-bs-theme') || 'light');

    if (button) {
        button.addEventListener('click', function () {
            const theme = root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
            try { localStorage.setItem(STORAGE_KEY, theme); } catch (e) { /* private mode etc. */ }
            apply(theme);
        });
    }

    if (window.matchMedia) {
        window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', function (e) {
            const saved = savedTheme();
            if (saved !== 'light' && saved !== 'dark') apply(e.matches ? 'dark' : 'light');
        });
    }
})();
