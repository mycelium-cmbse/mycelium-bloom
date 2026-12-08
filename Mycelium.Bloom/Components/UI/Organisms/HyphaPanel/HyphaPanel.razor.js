// The rows of the conversation, as the HyphaPanel organism renders them in its transcript.
const rowsSelector = ":scope > .mb-hypha-panel__rows";
const question = ".mb-hypha-panel__question";

// The dots and the invitation are not rows of the conversation: an answer starts after the last real row.
const notARow = ".mb-hypha-panel__dots, .mb-hypha-panel__empty";

// What the user does to scroll the transcript by hand.
const scrollGestures = ["wheel", "touchstart", "pointerdown", "keydown"];

/**
 * Follows the answers of Hypha in its transcript. A turn starts at the question of the user, or after the last row when an
 * app asks Hypha. The transcript scrolls with the answer until the start of the turn reaches its top, then stays there, so
 * that a long answer is read from its beginning. Scrolling by hand stops the follow until the next turn; the panel shown
 * again starts at the last question.
 * @param {HTMLElement} transcript The scrolling transcript of the panel.
 * @returns {{dispose: Function}} The follow, to dispose with the panel.
 */
export function followAnswers(transcript) {
    const rows = transcript.querySelector(rowsSelector);
    const gestures = new AbortController();

    // Where the followed turn starts: the top of its question, or the bottom of the row after which its answer comes.
    let start = null;
    let questionCount = 0;
    let wasAnswering = false;
    let wasShown = false;

    /** Scrolls towards the start of the followed turn, never beyond it. */
    const place = () => {
        if (start?.row.isConnected !== true || transcript.clientHeight === 0) {
            return;
        }

        const bounds = start.row.getBoundingClientRect();
        const padding = Number.parseFloat(getComputedStyle(transcript).paddingTop) || 0;
        const offset = transcript.scrollTop + (start.atBottom ? bounds.bottom : bounds.top) - transcript.getBoundingClientRect().top - padding;

        transcript.scrollTop = Math.max(0, Math.min(offset, transcript.scrollHeight - transcript.clientHeight));
    };

    /** Starts a turn when a question comes, when an app asks Hypha or when the panel is shown again, then follows it. */
    const update = () => {
        const questions = rows.querySelectorAll(`:scope > ${question}`);
        const isAnswering = transcript.getAttribute("aria-busy") === "true";
        const isShown = transcript.clientHeight > 0;

        if (questions.length > questionCount || (isShown && !wasShown)) {
            start = questions.length > 0 ? { row: questions[questions.length - 1], atBottom: false } : null;
        } else if (isAnswering && !wasAnswering) {
            // The answer belongs to the last row: the question it answers, or the app that asked Hypha.
            const row = [...rows.children].findLast(child => !child.matches(notARow));
            start = row ? { row, atBottom: !row.matches(question) } : null;
        }

        questionCount = questions.length;
        wasAnswering = isAnswering;
        wasShown = isShown;
        place();
    };

    const changes = new MutationObserver(update);
    changes.observe(rows, { childList: true });
    changes.observe(transcript, { attributeFilter: ["aria-busy"] });

    // The answer grows, an app takes its height, or the panel is shown again.
    const sizes = new ResizeObserver(update);
    sizes.observe(transcript);
    sizes.observe(rows);

    for (const gesture of scrollGestures) {
        transcript.addEventListener(gesture, () => { start = null; }, { passive: true, signal: gestures.signal });
    }

    update();

    return {
        dispose() {
            gestures.abort();
            changes.disconnect();
            sizes.disconnect();
        }
    };
}
