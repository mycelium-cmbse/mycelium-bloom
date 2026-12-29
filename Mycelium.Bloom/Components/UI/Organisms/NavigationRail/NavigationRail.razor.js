/**
 * @file Refreshes rail anchors during capture, before Blazor or native navigation reads href.
 * Only names are decoded for matching C#'s allowed keys; matching entries travel unchanged.
 */

const activationEvents = ["click", "auxclick", "contextmenu"];

/**
 * @param {URL} url The source or destination address.
 * @param {string} path The base-relative workspace directory.
 * @returns {boolean} Whether the address belongs to this application workspace.
 */
function inWorkspace(url, path) {
    return url.href.startsWith(document.baseURI) && url.href.slice(document.baseURI.length).toLowerCase().startsWith(path);
}

/**
 * @param {Event} event A link activation or native link menu request.
 * @returns {void}
 */
function refreshLink(event) {
    const link = event.target.closest("a[data-canonical-href]");
    if (!link) {
        return;
    }

    const { canonicalHref, project, organization, selection } = link.dataset;
    const source = new URL(window.location.href);
    const path = event.currentTarget.dataset.workspacePath;
    if (!inWorkspace(source, path) || !inWorkspace(new URL(canonicalHref, document.baseURI), path)) {
        link.setAttribute("href", canonicalHref);
        return;
    }

    const keys = new Set([project, organization, selection].filter(Boolean).map(key => key.toLowerCase()));
    const parameters = source.search.slice(1).split("&").filter(entry => {
        const [name] = new URLSearchParams("?" + entry).keys();
        return keys.has(name?.toLowerCase());
    });

    const hash = canonicalHref.indexOf("#");
    const route = hash < 0 ? canonicalHref : canonicalHref.slice(0, hash);
    const separator = route.includes("?") ? "&" : "?";
    const suffix = parameters.length ? separator + parameters.join("&") : "";
    link.setAttribute("href", route + suffix + canonicalHref.slice(route.length));
}

/**
 * @param {HTMLElement|null} root The mounted rail; repeated registration is idempotent.
 * @returns {void}
 */
export function register(root) {
    for (const type of activationEvents) {
        root?.addEventListener(type, refreshLink, true);
    }
}

/**
 * @param {HTMLElement|null} root The retiring rail.
 * @returns {void}
 */
export function dispose(root) {
    for (const type of activationEvents) {
        root?.removeEventListener(type, refreshLink, true);
    }
}
