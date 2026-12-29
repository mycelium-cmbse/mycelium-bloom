/**
 * Clipboard module of the Clipboard component: writes a text and reports whether the browser accepted it.
 */

/**
 * Writes the text to the clipboard without throwing to the .NET caller.
 * @param {string} text The text to copy.
 * @param {{writeText: function(string): Promise<void>}|undefined} clipboard The clipboard API, the browser's by default.
 * @returns {Promise<boolean>} Whether the browser accepted the text.
 */
export async function copyText(text, clipboard = globalThis.navigator?.clipboard) {
    if (typeof clipboard?.writeText !== "function") {
        return false;
    }

    try {
        await clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
}
