/**
 * @file Refreshes rail anchors during capture, before Blazor or native navigation reads href.
 * C# supplies the canonical route and inheritable keys; the browser reads only the published
 * address, never resolves model identities or carries inspection history.
 */

const activationEvents = ["click", "auxclick", "contextmenu"];
const dashedGuid = /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i;

/**
 * @param {string} value The project query value.
 * @returns {boolean} Whether the address contains a standard project identifier.
 */
function isProject(value) {
    const id = value.trim();
    if (id.startsWith("{0x") || id.startsWith("{0X")) {
        return /^\{0x[\da-f]{1,8},0x[\da-f]{1,4},0x[\da-f]{1,4},\{(?:0x[\da-f]{1,2},){7}0x[\da-f]{1,2}\}\}$/i.test(id.replaceAll(/\s/g, ""));
    }

    if ((id.startsWith("{") && id.endsWith("}")) || (id.startsWith("(") && id.endsWith(")"))) {
        return dashedGuid.test(id.slice(1, -1));
    }

    return dashedGuid.test(id) || /^[\da-f]{32}$/i.test(id);
}

/**
 * @param {URLSearchParams} query The current browser query.
 * @param {string} key A permitted query name.
 * @param {boolean} [allowIdentical] Whether identical repeated selections canonicalize to one value.
 * @returns {string|undefined} The unambiguous nonblank value.
 */
function readValue(query, key, allowIdentical = false) {
    if (!key) {
        return undefined;
    }

    const values = [...query].filter(([name]) => name.toLowerCase() === key.toLowerCase()).map(([, value]) => value);
    const [first] = values;
    return first?.trim() && (values.length === 1 || (allowIdentical && values.every(value => value === first))) ? first : undefined;
}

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

    const parameters = [];
    const projectId = readValue(source.searchParams, project);
    if (projectId && isProject(projectId)) {
        parameters.push(project + "=" + encodeURIComponent(projectId));
        const slug = readValue(source.searchParams, organization);
        if (slug) {
            parameters.push(organization + "=" + encodeURIComponent(slug));
        }
    }

    const selected = readValue(source.searchParams, selection, true);
    if (selected) {
        parameters.push(selection + "=" + encodeURIComponent(selected));
    }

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
