// Shared assignment success overlay controller.
//
// The markup is built here and injected into <div id="assignmentSuccessRoot">.
// Pages call:
//
//   assignmentSuccess.show({
//     title: "Assignment added",
//     message: "Assignment 6 has been added to Software Engineering.",
//     note: "Returning to the list...",
//     duration: 1500,
//     onDone: () => { ... },
//   });
//
// The card hides itself after `duration` ms and then runs `onDone`, which is
// where the page reloads its data or navigates back.

(function () {
    "use strict";

    const ROOT_ID = "assignmentSuccessRoot";
    const DEFAULT_DURATION = 1500;

    let timerId = null;

    function ensureRoot() {
        let root = document.getElementById(ROOT_ID);

        if (!root) {
            root = document.createElement("div");
            root.id = ROOT_ID;
            document.body.append(root);
        }

        return root;
    }

    function clearTimer() {
        if (timerId !== null) {
            window.clearTimeout(timerId);
            timerId = null;
        }
    }

    function hide() {
        clearTimer();

        const root = document.getElementById(ROOT_ID);

        if (!root) {
            return;
        }

        root.hidden = true;
        root.replaceChildren();
    }

    function show(options) {
        const settings = options || {};

        if (typeof settings.title !== "string" || settings.title === "") {
            return;
        }

        const root = ensureRoot();
        const overlay = document.createElement("div");
        overlay.className = "assignment-success-overlay";

        const card = document.createElement("div");
        card.className = "assignment-success-card";
        card.setAttribute("role", "status");
        card.setAttribute("aria-live", "polite");

        const mark = document.createElement("div");
        mark.className = "assignment-success-mark";
        mark.setAttribute("aria-hidden", "true");
        mark.textContent = "\u2713";

        const title = document.createElement("p");
        title.className = "assignment-success-title";
        title.textContent = settings.title;

        card.append(mark, title);

        if (typeof settings.message === "string" && settings.message !== "") {
            const message = document.createElement("p");
            message.className = "assignment-success-message";
            message.textContent = settings.message;
            card.append(message);
        }

        if (typeof settings.note === "string" && settings.note !== "") {
            const note = document.createElement("p");
            note.className = "assignment-success-note";
            note.textContent = settings.note;
            card.append(note);
        }

        overlay.append(card);
        root.replaceChildren(overlay);
        root.hidden = false;

        clearTimer();

        const duration =
            typeof settings.duration === "number" && settings.duration > 0
                ? settings.duration
                : DEFAULT_DURATION;

        timerId = window.setTimeout(() => {
            timerId = null;
            hide();

            if (typeof settings.onDone === "function") {
                settings.onDone();
            }
        }, duration);
    }

    window.assignmentSuccess = { show, hide };
})();
