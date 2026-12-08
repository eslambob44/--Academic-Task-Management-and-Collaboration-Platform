// Frontend configuration - override in production
// For local development, this defaults to localhost
// For production, replace this file or set window.API_BASE_URL before loading api-core.js

(function () {
    // Default to localhost for development
    const DEFAULT_API_BASE_URL = "https://localhost:7062";

    // Allow override via window.API_BASE_URL (set in index.html before loading scripts)
    // Or via meta tag: <meta name="api-base-url" content="https://api.yourdomain.com">
    const metaTag = document.querySelector('meta[name="api-base-url"]');
    const metaUrl = metaTag ? metaTag.getAttribute("content") : null;

    window.API_BASE_URL = (window.API_BASE_URL || metaUrl || DEFAULT_API_BASE_URL).replace(/\/$/, "");
})();