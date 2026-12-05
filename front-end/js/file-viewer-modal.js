// Shared file viewer modal for PDFs and images.
// Usage:
//   fileViewerModal.show({ url: blobUrl, filename: "document.pdf", mimeType: "application/pdf" });

(function () {
    "use strict";

    const ROOT_ID = "fileViewerModalRoot";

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

    function show(options) {
        const settings = Object.assign({
            url: "",
            filename: "file",
            mimeType: ""
        }, options || {});

        const category = getMimeCategory(settings.mimeType);
        if (category === "unknown") {
            // Fallback to download
            const link = document.createElement("a");
            link.href = settings.url;
            link.download = settings.filename;
            document.body.append(link);
            link.click();
            link.remove();
            return Promise.resolve();
        }

        return new Promise(function (resolve) {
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

            if (category === "image") {
                const img = document.createElement("img");
                img.src = settings.url;
                img.alt = settings.filename;
                img.className = "file-viewer-image";
                content.append(img);
            } else if (category === "pdf") {
                const iframe = document.createElement("iframe");
                iframe.src = settings.url;
                iframe.className = "file-viewer-pdf";
                iframe.title = settings.filename;
                content.append(iframe);
            }

            const footer = document.createElement("footer");
            footer.className = "file-viewer-footer";

            const downloadBtn = document.createElement("button");
            downloadBtn.type = "button";
            downloadBtn.className = "file-viewer-download";
            downloadBtn.textContent = "Download";
            downloadBtn.addEventListener("click", function () {
                // For blob URLs, the download attribute works in most modern browsers
                // but to ensure the correct filename, we use the original filename
                const link = document.createElement("a");
                link.href = settings.url;
                link.download = settings.filename;
                link.style.display = "none";
                document.body.append(link);
                link.click();
                document.body.removeChild(link);
                // Note: URL.revokeObjectURL is handled by the caller's finally block
            });

            footer.append(downloadBtn);
            card.append(header, content, footer);
            overlay.append(card);
            root.append(overlay);

            // Force reflow for animation
            overlay.offsetHeight;
            overlay.classList.add("is-open");
            card.classList.add("is-open");

            function close() {
                overlay.classList.remove("is-open");
                card.classList.remove("is-open");
                setTimeout(function () {
                    if (root.contains(overlay)) {
                        root.removeChild(overlay);
                    }
                    resolve();
                }, 200);
            }

            closeBtn.addEventListener("click", close);
            overlay.addEventListener("click", function (e) {
                if (e.target === overlay) close();
            });

            // ESC key
            function onKeyDown(e) {
                if (e.key === "Escape") {
                    close();
                    document.removeEventListener("keydown", onKeyDown);
                }
            }
            document.addEventListener("keydown", onKeyDown);
        });
    }

    window.fileViewerModal = { show };
})();