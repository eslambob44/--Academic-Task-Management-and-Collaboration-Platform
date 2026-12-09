// Shared file viewer modal for PDFs and images.
// Usage:
//   fileViewerModal.show({ url: blobUrl, filename: "document.pdf", mimeType: "application/pdf" });
//   fileViewerModal.show({ filename: "document.pdf", mimeType: "application/pdf", loading: true });
//   fileViewerModal.setContent({ url: blobUrl, filename: "document.pdf", mimeType: "application/pdf", blob: blob });

(function () {
    "use strict";

    const ROOT_ID = "fileViewerModalRoot";
    let currentOverlay = null;
    let currentCard = null;
    let currentContent = null;
    let currentFooter = null;
    let currentClosePromise = null;
    let currentSettings = null;
    let currentBlob = null;

    function ensureRoot() {
        let root = document.getElementById(ROOT_ID);
        if (!root) {
            root = document.createElement("div");
            root.id = ROOT_ID;
            document.body.append(root);
        }
        return root;
    }

    function getMimeCategory(mimeType) {
        if (!mimeType) return "unknown";
        if (mimeType.startsWith("image/")) return "image";
        if (mimeType === "application/pdf") return "pdf";
        return "unknown";
    }

    function createSpinner() {
        const spinner = document.createElement("div");
        spinner.className = "file-viewer-spinner";
        spinner.setAttribute("role", "status");
        spinner.setAttribute("aria-label", "Loading file...");
        spinner.innerHTML = `
            <svg class="file-viewer-spinner-svg" viewBox="0 0 50 50" aria-hidden="true">
                <circle class="file-viewer-spinner-circle" cx="25" cy="25" r="20" fill="none" stroke-width="4"></circle>
            </svg>
            <span class="file-viewer-loading-text">Loading file...</span>
        `;
        return spinner;
    }

    function createFileContent(category, settings) {
        if (category === "image") {
            const img = document.createElement("img");
            img.src = settings.url;
            img.alt = settings.filename;
            img.className = "file-viewer-image";
            return img;
        } else if (category === "pdf") {
            const iframe = document.createElement("iframe");
            iframe.src = settings.url;
            iframe.className = "file-viewer-pdf";
            iframe.title = settings.filename;
            return iframe;
        }
        return document.createElement("div");
    }

    function downloadFile(blob, filename) {
        // Create a fresh object URL for download - this works reliably with blob URLs
        const downloadUrl = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = downloadUrl;
        link.download = filename;
        link.style.display = "none";
        document.body.append(link);
        link.click();
        document.body.removeChild(link);
        // Revoke after a short delay to allow the download to start
        setTimeout(function () {
            URL.revokeObjectURL(downloadUrl);
        }, 100);
    }

    function buildModal(settings, isLoading) {
        const root = ensureRoot();
        const overlay = document.createElement("div");
        overlay.className = "file-viewer-overlay";

        const card = document.createElement("div");
        card.className = "file-viewer-card";
        card.setAttribute("role", "dialog");
        card.setAttribute("aria-modal", "true");
        card.setAttribute("aria-labelledby", "fileViewerTitle");

        const header = document.createElement("header");
        header.className = "file-viewer-header";

        const title = document.createElement("h3");
        title.id = "fileViewerTitle";
        title.className = "file-viewer-title";
        title.textContent = settings.filename;

        const closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.className = "file-viewer-close";
        closeBtn.setAttribute("aria-label", "Close");
        closeBtn.innerHTML = `<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"></line><line x1="6" y1="6" x2="18" y2="18"></line></svg>`;

        header.append(title, closeBtn);

        const content = document.createElement("div");
        content.className = "file-viewer-content";

        if (isLoading) {
            content.append(createSpinner());
            content.classList.add("file-viewer-content--loading");
        } else {
            const category = getMimeCategory(settings.mimeType);
            const fileElement = createFileContent(category, settings);
            content.append(fileElement);
        }

        const footer = document.createElement("footer");
        footer.className = "file-viewer-footer";

        const downloadBtn = document.createElement("button");
        downloadBtn.type = "button";
        downloadBtn.className = "file-viewer-download";
        downloadBtn.textContent = "Download";
        // Hidden during loading
        if (isLoading) {
            downloadBtn.style.display = "none";
        }
        downloadBtn.addEventListener("click", function () {
            if (currentBlob) {
                downloadFile(currentBlob, settings.filename);
            } else {
                // Fallback for when blob is not available (direct URL show)
                const link = document.createElement("a");
                link.href = settings.url;
                link.download = settings.filename;
                link.style.display = "none";
                document.body.append(link);
                link.click();
                document.body.removeChild(link);
            }
        });

        footer.append(downloadBtn);
        card.append(header, content, footer);
        overlay.append(card);
        root.append(overlay);

        return { overlay, card, content, footer, closeBtn, downloadBtn };
    }

    function showModal(modal) {
        const { overlay, card } = modal;
        // Force reflow for animation
        overlay.offsetHeight;
        overlay.classList.add("is-open");
        card.classList.add("is-open");
    }

    function closeModal(modal, resolve) {
        const { overlay, card } = modal;
        overlay.classList.remove("is-open");
        card.classList.remove("is-open");
        setTimeout(function () {
            const root = document.getElementById(ROOT_ID);
            if (root && root.contains(overlay)) {
                root.removeChild(overlay);
            }
            if (resolve) resolve();
        }, 200);
    }

    function show(options) {
        const settings = Object.assign({
            url: "",
            filename: "file",
            mimeType: "",
            loading: false,
            blob: null
        }, options || {});

        const category = getMimeCategory(settings.mimeType);
        if (category === "unknown" && !settings.loading) {
            // Fallback to download
            if (settings.blob) {
                downloadFile(settings.blob, settings.filename);
            } else {
                const link = document.createElement("a");
                link.href = settings.url;
                link.download = settings.filename;
                document.body.append(link);
                link.click();
                link.remove();
            }
            return Promise.resolve();
        }

        currentSettings = settings;
        currentBlob = settings.blob || null;
        const isLoading = settings.loading === true;

        return new Promise(function (resolve) {
            const modal = buildModal(settings, isLoading);
            currentOverlay = modal.overlay;
            currentCard = modal.card;
            currentContent = modal.content;
            currentFooter = modal.footer;
            currentClosePromise = { resolve };

            showModal(modal);

            function close() {
                closeModal(modal, currentClosePromise?.resolve);
                currentOverlay = currentCard = currentContent = currentFooter = currentClosePromise = currentSettings = currentBlob = null;
                document.removeEventListener("keydown", onKeyDown);
            }

            modal.closeBtn.addEventListener("click", close);
            modal.overlay.addEventListener("click", function (e) {
                if (e.target === modal.overlay) close();
            });

            // ESC key
            function onKeyDown(e) {
                if (e.key === "Escape") {
                    close();
                }
            }
            document.addEventListener("keydown", onKeyDown);
        });
    }

    function setContent(options) {
        if (!currentOverlay || !currentCard || !currentContent || !currentFooter) {
            // Modal not open, just show normally
            return show(options);
        }

        const settings = Object.assign({}, currentSettings, options || {});
        currentSettings = settings;
        currentBlob = settings.blob || null;

        const category = getMimeCategory(settings.mimeType);
        if (category === "unknown") {
            // Fallback to download
            if (currentBlob) {
                downloadFile(currentBlob, settings.filename);
            } else {
                const link = document.createElement("a");
                link.href = settings.url;
                link.download = settings.filename;
                document.body.append(link);
                link.click();
                link.remove();
            }
            closeModal({ overlay: currentOverlay, card: currentCard }, currentClosePromise?.resolve);
            currentOverlay = currentCard = currentContent = currentFooter = currentClosePromise = currentSettings = currentBlob = null;
            return Promise.resolve();
        }

        // Replace loading spinner with actual content
        currentContent.innerHTML = "";
        currentContent.classList.remove("file-viewer-content--loading");
        const fileElement = createFileContent(category, settings);
        currentContent.append(fileElement);

        // Update title if filename changed
        const title = currentCard.querySelector(".file-viewer-title");
        if (title) title.textContent = settings.filename;

        // Show download button now that content is loaded
        const downloadBtn = currentFooter.querySelector(".file-viewer-download");
        if (downloadBtn) {
            downloadBtn.style.display = "inline-flex";
        }

        return Promise.resolve();
    }

    function hide() {
        if (currentOverlay && currentCard && currentClosePromise) {
            closeModal({ overlay: currentOverlay, card: currentCard }, currentClosePromise.resolve);
            currentOverlay = currentCard = currentContent = currentFooter = currentClosePromise = currentSettings = currentBlob = null;
        }
    }

    window.fileViewerModal = { show, setContent, hide };
})();